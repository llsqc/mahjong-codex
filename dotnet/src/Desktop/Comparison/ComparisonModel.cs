using System.Collections.Immutable;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Comparison;

public sealed record RiskRow(string Seat, bool? Declared, string Risk, string Evidence, string River)
{
    public string Riichi => Declared switch { true => "立直", false => "未立直", _ => "立直未知" };
}

public sealed record ComparisonRow(TrialSelection Selection, string Label, bool Primary, bool Selected,
    string Metrics, string Improvements, string Goal, string? Reason, ImmutableArray<RiskRow> Risks)
{
    public TileMark Mark => Primary ? TileMark.Primary : TileMark.Candidate;
    public Tile? Tile => Selection.Action.Move.Tile;
    public string Summary => string.Join("　", Risks.Select(r => $"{r.Seat} {r.Riichi} · {r.Risk}"));
}

[Flags]
public enum DetailTrigger { None = 0, Preference = 1, Response = 2, Split = 4, Upper = 8, Across = 16, Lower = 32 }

public sealed record ComparisonModel(DecisionKey Key, DetailTrigger Triggers, string Heading, string? Primary,
    ComparisonRow? Focus, bool Trial, ImmutableArray<ComparisonRow> Rows, string? Agreement,
    string? Codex, string? Akagi, string? ChoiceReason, DisplayCommands Commands)
{
    public bool Detailed => Triggers != DetailTrigger.None;

    public bool ExpandAfter(ComparisonModel? previous, bool expanded)
    {
        if (previous == null || previous.Key != Key) return Detailed;
        if ((Triggers & ~previous.Triggers) != 0) return true;
        return expanded && (Detailed || !previous.Detailed);
    }

    public string ListTitle => $"全部候选 · {Rows.Length}";

    // IDisplaySink receives snapshot.At(clock.Now). Only the host knows the clock origin
    // and must also publish expiry. Recheck structure at the latest published verification.
    public static ComparisonModel? FromPublished(DisplaySnapshot snapshot, DisplayCommands commands)
    {
        if (snapshot.Turn is not { } turn) return null;
        var verified = new[] { turn.Primary, turn.Codex, turn.Akagi }
            .Where(s => s != null && s.VerifiedAt >= TimeSpan.Zero && s.VerifiedAt < turn.Deadline)
            .Select(s => s!.VerifiedAt).DefaultIfEmpty().Max();
        return Create(snapshot, verified, commands);
    }

    public static ComparisonModel? Create(DisplaySnapshot snapshot, TimeSpan now, DisplayCommands commands)
    {
        var current = snapshot.At(now);
        if (current.Turn is not { } turn || current.Position is not { } state) return null;

        var focus = current.Trial?.Action ?? turn.Primary?.Action;
        var rows = ImmutableArray.CreateBuilder<ComparisonRow>();
        var evidence = (turn.Candidates ?? []).ToLookup(c => c.Action.Id);
        foreach (var action in turn.Legal.Actions)
        {
            // Ambiguous facts cannot safely be assigned to a candidate.
            var matches = evidence[action.Id];
            var facts = matches.Count() == 1 ? matches.First() : null;
            rows.Add(new(new(turn.Key, action), Describe(action, state.Self),
                action.Id == turn.Primary?.Action.Id, action.Id == focus?.Id,
                $"向听 {Value(facts?.Shanten)}　未见进张上限 {Value(facts?.UnseenUpper, " 张")}",
                Outs(facts), $"打点范围 {Text(facts?.PointsRange)}　顺位目标 {Text(facts?.PlacementGoal)}",
                facts?.Reason, Risks(state, facts)));
        }

        string? Advice(Suggestion? item) => item == null ? null :
            $"{item.Source switch { AdviceSource.Cloud => "Codex", AdviceSource.Akagi => "Akagi", _ => "本地" }} · " +
            $"{Describe(item.Action, state.Self)}　理由 {Text(item.Reason)}";

        var pair = turn.Codex != null && turn.Akagi != null;
        var split = turn.HasDisagreement(now);
        var selected = rows.FirstOrDefault(r => r.Selected);
        var triggers = current.Preferences?.Layout == BaseLayout.Detailed
            ? DetailTrigger.Preference : DetailTrigger.None;
        if (turn.IsResponse) triggers |= DetailTrigger.Response;
        if (split) triggers |= DetailTrigger.Split;
        if (rows.Any(r => r.Risks[0].Declared == true)) triggers |= DetailTrigger.Upper;
        if (rows.Any(r => r.Risks[1].Declared == true)) triggers |= DetailTrigger.Across;
        if (rows.Any(r => r.Risks[2].Declared == true)) triggers |= DetailTrigger.Lower;
        return new(turn.Key, triggers, turn.IsResponse ? "合法应答" : "三家危险度",
            Advice(turn.Primary), selected, current.Trial != null, rows.ToImmutable(),
            pair ? split ? "同巡分歧" : "同巡一致" : null,
            pair ? Advice(turn.Codex) : null, pair ? Advice(turn.Akagi) : null,
            pair && !string.IsNullOrWhiteSpace(turn.ChoiceReason) ? $"选择理由　{turn.ChoiceReason}" : null,
            commands);
    }

    private static string Value(int? n, string suffix = "") => n is null ? "未知" : $"{n}{suffix}";
    private static string Text(string? text) => string.IsNullOrWhiteSpace(text) ? "未知" : text;
    private static string Name(Tile tile) => TileLabel.Describe(tile).Name;

    private static string Outs(CandidateEvidence? facts) =>
        facts?.Improvements is not { IsDefault: false } tiles ? "进张明细未知" :
        tiles.IsEmpty ? "无进张" : $"进张 {tiles.Length} 种　" +
            string.Join("、", tiles.Select(t => $"{Name(t.Tile)} × {Value(t.Unseen)}"));

    private static readonly string[] Seats = ["自己", "下家", "对家", "上家"];

    private static ImmutableArray<RiskRow> Risks(State state, CandidateEvidence? facts)
    {
        var result = ImmutableArray.CreateBuilder<RiskRow>();
        foreach (var (seat, offset) in new[] { (Opponent.Upper, 3), (Opponent.Across, 2), (Opponent.Lower, 1) })
        {
            var index = (state.Self + offset) % 4;
            var risk = facts?.Risks is { IsDefault: false } risks ? risks.FirstOrDefault(r => r.Seat == seat) : null;
            var riichi = state.Riichi?[index] ?? risk?.Riichi;
            var river = state.Discards[index];
            var estimate = string.IsNullOrWhiteSpace(risk?.Estimate) ? "" : $"（估计 {risk.Estimate}）";
            result.Add(new(Seats[offset], riichi, Text(risk?.Text) + estimate,
                $"依据 {Text(risk?.RiverEvidence)}", river.IsEmpty ? "牌河为空" :
                "牌河 " + string.Join(" ", river.Select(d => Name(d.Tile) + (d.CalledBy == null ? "" : "（被鸣）")))));
        }
        return result.ToImmutable();
    }

    private static string Describe(GameAction action, int self)
    {
        var move = action.Move;
        var kind = move.Kind switch
        {
            "discard" => "打", "riichi" => "立直打", "chi" => "吃", "pon" => "碰",
            "daiminkan" => "大明杠", "ankan" => "暗杠", "kakan" => "加杠",
            "ron" => "荣和", "tsumo" => "自摸", "pass" => "过", _ => "未知动作"
        };
        if (move.Tile is { } tile) kind += $" {Name(tile)}";
        if (move.Tsumogiri is bool drawn) kind += drawn ? " · 摸切" : " · 手切";
        if (move.Target is int target) kind += $" · {Seats[(target - self + 4) % 4]}";
        if (!move.Consumed.IsEmpty) kind += $" · 消耗 {string.Join("、", move.Consumed.Select(Name))}";
        return kind;
    }
}
