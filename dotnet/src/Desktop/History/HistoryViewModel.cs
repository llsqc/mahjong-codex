using System.Collections.Immutable;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.History;

public sealed record HistoryGroup(string Label, ImmutableArray<HistoryRow> Rows)
{
    public override string ToString() => Label;
}
public sealed record HistoryRow(HistoryKey Key, string Label, HistoryDetail Detail)
{
    public override string ToString() => Label;
}

public sealed record HistoryDetail(string Heading, ImmutableArray<Tile?> Hand, string HandLabel,
    string Recommendation, string Origin, string Reason, string Played, string Difference)
{
    public Tile? Draw { get; init; }
    const string Missing = "未记录";

    internal static string Round(State? state)
    {
        var wind = state?.RoundWind switch { "E" => "东", "S" => "南", "W" => "西", "N" => "北", _ => null };
        var round = wind != null && state?.RoundNumber is int n ? $"{wind}{"〇一二三四"[n]}局" : "局次未记录";
        return state?.Honba is int count ? $"{round} · {count} 本场" : round;
    }

    static string Describe(GameAction? action)
    {
        if (action == null) return Missing;
        var move = action.Move;
        var text = move.Kind switch
        {
            "discard" => "打", "riichi" => "立直打", "chi" => "吃", "pon" => "碰",
            "daiminkan" => "大明杠", "ankan" => "暗杠", "kakan" => "加杠",
            "ron" => "荣和", "tsumo" => "自摸", "pass" => "过", _ => Missing
        };
        if (move.Tile != null) text += " " + TileLabel.Describe(move.Tile).Name;
        if (move.Tsumogiri is bool drawn) text += drawn ? " 摸切" : " 手切";
        if (move.Target is int target && move.Kind != "tsumo") text += $" · 来自座位 {target}";
        if (!move.Consumed.IsEmpty)
            text += " · 使用 " + string.Join("、", move.Consumed.Select(t => TileLabel.Describe(t).Name));
        return text;
    }

    internal static HistoryDetail From(HistoryEntry entry, bool demo = false)
    {
        var state = entry.Position;
        var source = demo ? "合成演示" : entry.Source switch
        {
            TableSourceKind.AkagiLog => "Akagi 日志", TableSourceKind.SteamVision => "Steam 视觉", _ => "来源未知"
        };
        var format = state?.MatchFormat switch { "east_only" => "东风战 · ", "hanchan" => "半庄战 · ", _ => "" };
        var heading = $"{format}{Round(state)} · 第 {entry.Key.Turn} 巡 · {source}";
        var handLabel = state == null ? "当时手牌 · 未记录" : "当时手牌";
        if (state?.Draw != null) handLabel += $"（含摸牌 {TileLabel.Describe(state.Draw).Name}）";
        var advised = entry.Recommended;
        var origin = advised == null ? Missing : entry.Origin switch
        {
            AdviceSource.Cloud => "Codex", AdviceSource.Akagi => "Akagi", AdviceSource.Offline => "离线", _ => Missing
        };
        if (demo && origin != Missing) origin += " · 模拟";
        var difference = advised == null || entry.Played == null ? "证据不足，无法比较" :
            DisplayTurn.SameMove(advised, entry.Played) ? "动作相同" : "动作不同";
        var reason = entry.Reason;
        if (string.IsNullOrWhiteSpace(reason) && advised != null && entry.Evidence is { } evidence &&
            evidence.Action.Id == advised.Id && DisplayTurn.SameMove(evidence.Action, advised))
            reason = evidence.Reason;
        // Only accept the host's redacted explanation. Never render keys, IDs or raw records.
        if ((!demo && advised == null) || string.IsNullOrWhiteSpace(reason) || reason.IndexOfAny(['/', '\\', '@']) >= 0 ||
            reason.Any(char.IsControl)) reason = Missing;
        return new(heading, state?.Hand ?? [], handLabel, Describe(advised), origin, reason,
            Describe(entry.Played), difference) { Draw = state?.Draw };
    }
}

public sealed class HistoryViewModel(DisplayCommands commands) : IDisplaySink
{
    readonly System.Windows.Input.ICommand? select = commands.SelectHistory;
    ImmutableArray<HistoryEntry> entries = [];
    public ImmutableArray<HistoryGroup> Groups { get; private set; } = [];
    public HistoryGroup? Group { get; private set; }
    public HistoryRow? Current { get; private set; }
    public string Title { get; private set; } = "对局记录";
    public string Result { get; private set; } = "";
    public string Annotation { get; private set; } = "";
    public System.Windows.Input.ICommand? Home { get; } = commands.DemoCommand;
    bool simulated;
    public bool CanSelect => select != null && !Groups.IsEmpty;
    public string Status { get; private set; } = "暂无可复盘的牌局";
    public static bool IsNarrow(double width) => width < 680;

    public void Present(DisplaySnapshot snapshot)
    {
        var data = snapshot.History is { IsDefault: false } rows ? rows : [];
        var demo = snapshot.Demo;
        Title = demo == null ? "对局记录" :
            $"{demo.MatchTitle} · {demo.HandLabel} · 第 {demo.TurnNumber} 巡";
        Result = demo == null ? "" :
            $"合成演示　 本局结算 · {Known(demo.Settlement)}　 全场终分 · {Known(demo.FinalScores)}";
        if (entries != data || simulated != (demo != null))
        {
            simulated = demo != null;
            entries = data;
            var keys = new HashSet<HistoryKey>();
            if (entries.Any(e => e?.Key is not { Generation: > 0, Turn: > 0 } k ||
                string.IsNullOrWhiteSpace(k.HandInstance) || !keys.Add(k)))
            {
                Groups = [];
            }
            else
            {
                Groups = [.. entries.GroupBy(e => (e.Key.Generation, e.Key.HandInstance))
                    .Select((hand, i) => new HistoryGroup($"第 {i + 1} 局记录 · {HistoryDetail.Round(hand.First().Position)}",
                        [.. hand.OrderBy(e => e.Key.Turn).Select(ToRow)]))];
            }
        }
        var key = snapshot.SelectedHistory ?? (simulated ? null : Current?.Key);
        var row = Groups.SelectMany(g => g.Rows).FirstOrDefault(r => r.Key == key);
        if (!simulated && row == null && snapshot.SelectedHistory == null) row = Groups.FirstOrDefault()?.Rows[0];
        SetCurrent(row);
        if (simulated && snapshot.SelectedHistory == null && !Groups.IsEmpty) Status = "请选择一巡";
        // Playback notes belong only to the explicitly selected turn.
        if (demo != null && row != null && row.Key.Turn == demo.TurnNumber)
        {
            var notes = new List<string>();
            void Add(string label, string? value)
            {
                if (!string.IsNullOrWhiteSpace(value) && value.IndexOfAny(['/', '\\', '@']) < 0 &&
                    !value.Any(char.IsControl)) notes.Add($"{label} · {value}");
            }
            Add("模拟批注", demo.Explanation);
            Add("Akagi 模拟", demo.AkagiText);
            Add("Codex 模拟", demo.CodexText);
            Add("动作批注", demo.ActualText);
            Annotation = string.Join("　", notes);
        }
    }

    static string Known(string? value) => string.IsNullOrWhiteSpace(value) ? "未知" : value;

    HistoryRow ToRow(HistoryEntry entry)
    {
        var detail = HistoryDetail.From(entry, simulated);
        var incomplete = entry.Position == null || entry.Position.HistoryComplete == false ||
            entry.Position.Hand.Contains(null) || entry.Recommended == null || entry.Played == null ||
            entry.Origin == null || detail.Reason == "未记录";
        return new(entry.Key, $"第 {entry.Key.Turn} 巡 · {(incomplete ? "记录不完整" : "已记录")}",
            detail);
    }

    void SetCurrent(HistoryRow? row)
    {
        Annotation = "";
        Current = row;
        Group = row == null ? null : Groups.First(g => g.Rows.Contains(row));
        Status = entries.IsEmpty ? "暂无可复盘的牌局" : Groups.IsEmpty ? "记录不完整，无法定位巡次" :
            row == null ? "此局无记录，请重新选择" : "";
    }

    public HistoryRow? Neighbor(int step)
    {
        if (Group == null || Current == null || step is not (-1 or 1)) return null;
        int index = Group.Rows.IndexOf(Current) + step;
        return index >= 0 && index < Group.Rows.Length ? Group.Rows[index] : null;
    }

    public bool CanChoose(HistoryRow? row) => row != null && row != Current &&
        Groups.Any(g => g.Rows.Any(r => ReferenceEquals(r, row))) && select?.CanExecute(row.Key) == true;

    public void Choose(HistoryRow? row)
    {
        if (!CanChoose(row)) return;
        // The host may synchronously publish a replacement or clear the history.
        SetCurrent(row);
        select!.Execute(row!.Key);
    }
}
