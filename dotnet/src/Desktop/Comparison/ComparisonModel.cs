using System.Collections.Immutable;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Comparison;

public sealed record RiskRow(string Seat, bool? Declared, string Risk, string Evidence, string River)
{
    public string Brief { get; init; } = "依据未知";
    public string Level { get; init; } = "未知";
    public ImmutableArray<Tile> Tiles { get; init; } = [];
    public string Safety { get; init; } = "";
    public string Basis { get; init; } = "";
    public string Header => Seat + (Declared == true ? " ⚑" : Declared == null ? " ?" : "");
    public int Bars => Level switch { "现物" => 0, "低危" => 1, "中危" => 2, "高危" => 3, _ => -1 };
    public string Riichi => Declared switch { true => "立直", false => "未立直", _ => "立直未知" };
}

public sealed record ComparisonRow(TrialSelection Selection, string Label, bool Primary, bool Selected,
    string Metrics, string Improvements, string Goal, string? Reason, ImmutableArray<RiskRow> Risks)
{
    public CandidateEvidence? Facts { get; init; }
    public string ShortLabel => Selection.Action.Kind == "discard" && Tile is { } t
        ? TileLabel.Describe(t).Name : Label;
    public int ColumnSpan => IsDiscard ? 1 : 6;
    public bool IsDiscard => Selection.Action.Kind is "discard" or "riichi";
    public string Play => !IsDiscard || Tile == null ? Label :
        (Selection.Action.Kind == "riichi" ? "立直并" : "") +
        (Selection.Action.Move.Tsumogiri switch { true => "摸切", false => "手切", _ => "打出" }) +
        TileLabel.Describe(Tile).Name;
    public string Effect { get; init; } = "";
    public string Distance => Facts?.Shanten switch { null => "未知", 0 => "听牌", -1 => "和牌", var n => $"{n} 向听" };
    public string After => Facts?.Shanten == 0 ? "听牌 · 0 向听" : Distance;
    public ImmutableArray<Improvement> Outs => Facts?.Improvements is { IsDefault: false } items ? items : [];
    public string EmptyOuts => Facts?.Improvements is { IsDefault: false } ? "无进张" : "未知";
    public string Count => (Facts?.Improvements is { IsDefault: false } ? $"{Outs.Length} 种" : "",
        Facts?.UnseenUpper is int n ? $"{n} 张" : "") switch
    {
        ("", "") => "未知", ("", var total) => total, (var kinds, "") => kinds,
        (var kinds, var total) => $"{kinds} · {total}"
    };
    public string Kinds => Facts?.Improvements is { IsDefault: false } ? $"{Outs.Length}种" : "";
    public string Upper => Facts?.UnseenUpper is int n ? $"{n}张" : Kinds.Length == 0 ? "未知" : "";
    public string CompactCount => Count.Replace(" · ", " ");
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
    public string Subtitle { get; init; } = "";
    public string Note { get; init; } = "";
    public string Mode { get; init; } = "";
    public string Badge { get; init; } = "";
    public ComparisonRow? CloudMove { get; init; }
    public ComparisonRow? ReferenceMove { get; init; }
    public bool ShowSplit => Split && !Trial;
    public string Headline => Focus == null ? "暂无建议" : Trial && Focus.Selection.Action.Kind == "discard" ?
        $"试打 {Focus.ShortLabel}" : Focus.Play;
    public bool ShowMetrics => Focus?.IsDiscard == true && Focus.Facts != null;
    public bool ShowOuts => ShowMetrics && Focus?.Facts?.Improvements is { IsDefault: false };
    public bool ShowRiver => Focus?.IsDiscard == true;
    public bool ManyRows => Rows.Length > 3;
    public bool HasDiscards => Rows.Any(row => row.IsDiscard);
    public string ActionColumn => Rows.All(row => row.Selection.Action.Kind == "discard") ? "舍牌" : "操作";
    public bool ShowDetailsBar => HasExtra || Mode.Length > 0;
    public string Comparison => ComparisonCopy.Compare(this);
    public string Explanation => ComparisonCopy.Explain(this);
    public string Extra => ComparisonCopy.Detail(this);
    public bool HasExplanation => Explanation.Length > 0;
    public bool HasExtra => Extra.Length > 0;
    public bool ShowExplanation => HasExplanation || HasExtra;
    public bool HasComparison => Comparison.Length > 0;
    public bool ShowSubtitle { get; init; }
    public bool Split => Triggers.HasFlag(DetailTrigger.Split);
    public string Title => Trial ? "候选分析" : "本巡建议";
    public string ActionText => Focus is null ? "建议未知" : Trial ? $"试打 {Focus.ShortLabel}" :
        Focus.Selection.Action.Kind == "discard" ? $"打出 {Focus.ShortLabel}" : Focus.Label;
    public ImmutableArray<RiskRow> Seats { get; init; } = [];
    public int WatchIndex => Seats[0].Declared == true ? 0 : Seats[1].Declared == true ? 1 :
        Seats[2].Declared == true ? 2 : 1;
    public RiskRow Watch => Seats[WatchIndex];
    public IEnumerable<ComparisonRow> Candidates(bool all)
    {
        var ordered = Rows.OrderByDescending(r => r.Primary).ToList();
        if (all || ordered.Count <= 3) return ordered;
        if (Focus != null && !ordered.Take(3).Contains(Focus)) ordered[2] = Focus;
        return ordered.Take(3);
    }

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
        var current = snapshot.ForView(now);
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
                facts?.Reason, Risks(state, facts, action))
            {
                Facts = facts,
                Effect = ComparisonCopy.Effect(state, turn.Legal, action, facts)
            });
        }

        string? Advice(Suggestion? item) => item == null ? null :
            $"{item.Source switch { AdviceSource.Cloud => "Codex", AdviceSource.Akagi => "Akagi", _ => "本地" }} · " +
            Describe(item.Action, state.Self) + (item.Reason == "Akagi 模型参考" ? "" : $"　理由 {Text(item.Reason)}");

        var pair = turn.Codex != null && turn.Akagi != null;
        var split = current.Split(now);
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
            pair && current.Trial == null ? Advice(turn.Codex) : null, pair && current.Trial == null ? Advice(turn.Akagi) : null,
            pair && current.Trial == null && !string.IsNullOrWhiteSpace(turn.ChoiceReason) ? $"选择理由　{turn.ChoiceReason}" : null,
            commands)
        {
            Seats = selected?.Risks ?? Risks(state, null),
            CloudMove = rows.FirstOrDefault(r => r.Selection.Action.Id == turn.Codex?.Action.Id),
            ReferenceMove = rows.FirstOrDefault(r => r.Selection.Action.Id == turn.Akagi?.Action.Id),
            ShowSubtitle = current.Trial != null || current.Demo != null || (turn.Primary != null && !split && turn.Primary.Source != AdviceSource.Akagi),
            Subtitle = current.Trial != null ? rows.FirstOrDefault(r => r.Primary) is { } pick ?
                $"本巡首选仍为{pick.Play}。" : "本巡尚无首选。" :
                (turn.Primary?.Source switch { AdviceSource.Cloud => "Codex 判断", AdviceSource.Akagi => "Akagi 参考",
                    AdviceSource.Offline => current.IsPlayback && turn.Codex != null ? "Codex 判断" : "本地判断", _ => "来源未知" }) + (current.Demo != null ? " · 模拟" : ""),
            Badge = split ? "Codex 与 Akagi 分歧" : pair ? "与 Akagi 一致" :
                turn.Primary?.Source == AdviceSource.Akagi ? "仅 Akagi 参考" : "对照未知",
            Note = Text(selected?.Reason ?? (current.Trial == null && selected?.Primary == true &&
                turn.Primary?.Source != AdviceSource.Akagi ? turn.Primary?.Reason : null)),
            Mode = string.Join(" · ", new[]
            {
                current.Preferences?.DecisionMode switch { "deep" => "深度模式", "smart" => "智能模式", "fast" => "快速模式", _ => null },
                current.Preferences?.PlayStyle switch { "balanced" => "均衡", "safe" => "安全", "high_value" => "高打点", _ => null }
            }
                .Where(v => !string.IsNullOrWhiteSpace(v)))
        };
    }

    private static string Value(int? n, string suffix = "") => n is null ? "未知" : $"{n}{suffix}";
    private static string Text(string? text) => string.IsNullOrWhiteSpace(text) ? "未知" : text;
    private static string Name(Tile tile) => TileLabel.Describe(tile).Name;

    private static string Outs(CandidateEvidence? facts) =>
        facts?.Improvements is not { IsDefault: false } tiles ? "进张明细未知" :
        tiles.IsEmpty ? "无进张" : $"进张 {tiles.Length} 种　" +
            string.Join("、", tiles.Select(t => $"{Name(t.Tile)} × {Value(t.Unseen)}"));

    private static readonly string[] SeatNames = ["自己", "下家", "对家", "上家"];

    private static ImmutableArray<RiskRow> Risks(State state, CandidateEvidence? facts, GameAction? action = null)
    {
        var result = ImmutableArray.CreateBuilder<RiskRow>();
        foreach (var (seat, offset) in new[] { (Opponent.Upper, 3), (Opponent.Across, 2), (Opponent.Lower, 1) })
        {
            var index = (state.Self + offset) % 4;
            var risk = facts?.Risks is { IsDefault: false } risks && risks.Count(r => r.Seat == seat) == 1
                ? risks.First(r => r.Seat == seat) : null;
            var riichi = state.Riichi?[index] ?? risk?.Riichi;
            var river = state.Discards[index];
            var (safety, basis) = ComparisonCopy.Risk(SeatNames[offset], riichi, action, risk, state, index);
            var estimate = string.IsNullOrWhiteSpace(risk?.Estimate) ? "" : $"（估计 {risk.Estimate}）";
            result.Add(new(SeatNames[offset], riichi, Text(risk?.Text) + estimate,
                $"依据 {Text(risk?.RiverEvidence)}", river.IsEmpty ? "牌河为空" :
                "牌河 " + string.Join(" ", river.Select(d => Name(d.Tile) + (d.CalledBy == null ? "" : "（被鸣）"))))
            {
                Safety = safety, Basis = basis,
                Level = Text(risk?.Text), Brief = risk?.Brief ?? Text(risk?.RiverEvidence),
                Tiles = river.Select(d => d.Tile).ToImmutableArray()
            });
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
        if (move.Target is int target) kind += $" · {SeatNames[(target - self + 4) % 4]}";
        if (!move.Consumed.IsEmpty) kind += $" · 消耗 {string.Join("、", move.Consumed.Select(Name))}";
        return kind;
    }
}
