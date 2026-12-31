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

    internal static HistoryDetail From(HistoryEntry entry)
    {
        var state = entry.Position;
        var source = entry.Source switch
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
        var difference = advised == null || entry.Played == null ? "证据不足，无法比较" :
            DisplayTurn.SameMove(advised, entry.Played) ? "动作相同" : "动作不同";
        var reason = entry.Reason;
        if (string.IsNullOrWhiteSpace(reason) && advised != null && entry.Evidence is { } evidence &&
            evidence.Action.Id == advised.Id && DisplayTurn.SameMove(evidence.Action, advised))
            reason = evidence.Reason;
        // Only accept the host's redacted explanation. Never render keys, IDs or raw records.
        if (advised == null || string.IsNullOrWhiteSpace(reason) || reason.IndexOfAny(['/', '\\', '@']) >= 0 ||
            reason.Any(char.IsControl)) reason = Missing;
        return new(heading, state?.Hand ?? [], handLabel, Describe(advised), origin, reason,
            Describe(entry.Played), difference);
    }
}

public sealed class HistoryViewModel(DisplayCommands commands) : IDisplaySink
{
    readonly System.Windows.Input.ICommand? select = commands.SelectHistory;
    ImmutableArray<HistoryEntry> entries = [];
    public ImmutableArray<HistoryGroup> Groups { get; private set; } = [];
    public HistoryGroup? Group { get; private set; }
    public HistoryRow? Current { get; private set; }
    public bool CanSelect => select != null && !Groups.IsEmpty;
    public string Status { get; private set; } = "暂无可复盘的牌局";
    public static bool IsNarrow(double width) => width < 680;

    public void Present(DisplaySnapshot snapshot)
    {
        var data = snapshot.History is { IsDefault: false } rows ? rows : [];
        if (entries == data && (snapshot.SelectedHistory == null && Current != null ||
            snapshot.SelectedHistory != null && snapshot.SelectedHistory == Current?.Key)) return;
        if (entries != data)
        {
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
        var key = snapshot.SelectedHistory ?? Current?.Key;
        var row = Groups.SelectMany(g => g.Rows).FirstOrDefault(r => r.Key == key);
        if (row == null && snapshot.SelectedHistory == null) row = Groups.FirstOrDefault()?.Rows[0];
        SetCurrent(row);
    }

    static HistoryRow ToRow(HistoryEntry entry)
    {
        var detail = HistoryDetail.From(entry);
        var incomplete = entry.Position == null || entry.Position.HistoryComplete == false ||
            entry.Position.Hand.Contains(null) || entry.Recommended == null || entry.Played == null ||
            entry.Origin == null || detail.Reason == "未记录";
        return new(entry.Key, $"第 {entry.Key.Turn} 巡 · {(incomplete ? "记录不完整" : "已记录")}",
            detail);
    }

    void SetCurrent(HistoryRow? row)
    {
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
