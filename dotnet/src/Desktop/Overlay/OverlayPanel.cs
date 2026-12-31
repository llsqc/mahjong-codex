using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Overlay;

public sealed partial record OverlayPanel(string Header, string? Primary = null, Tile? Tile = null,
    string? Summary = null, string? Risks = null, string? Options = null,
    string? Comparison = null, string[]? Candidates = null)
{
    private static string Join(params string?[] parts) =>
        string.Join(" · ", parts.Where(x => !string.IsNullOrWhiteSpace(x)));

    private static string Describe(GameAction action, State state)
    {
        var text = AdvicePanel.Describe(action.Move);
        if (action.Move.Target is not int target) return text;
        return text + "（" + (((target - state.Self + 4) % 4) switch
            { 3 => "上家", 2 => "对家", 1 => "下家", _ => "自己" }) + "）";
    }

    private static string Stats(CandidateEvidence? row) => Join(
        row?.Shanten is int s ? s switch { -1 => "和牌", 0 => "听牌", _ => $"{s} 向听" } : null,
        row?.UnseenUpper is int count ? $"未见进张 ≤ {count} 张" : null);

    private static readonly string[] Seats = ["上家", "对家", "下家"];
    private static bool? Riichi(State? state, int index) => state?.Riichi?[(state.Self + 3 - index) % 4];

    private static string Risk(State state, CandidateEvidence? row, bool detail)
    {
        return string.Join(detail ? "\n" : "　", Seats.Select((seat, i) =>
        {
            var risk = row?.Risks is { IsDefault: false } risks
                ? risks.FirstOrDefault(r => (int)r.Seat == i) : null;
            var alert = (Riichi(state, i) ?? risk?.Riichi) == true ? "立直 " : "";
            return seat + " " + alert + Join(risk?.Text ?? "未知",
                risk?.Estimate is { } estimate ? $"估计 {estimate}" : null,
                detail ? risk?.RiverEvidence : null);
        }));
    }

    internal static OverlayPanel Create(DisplaySnapshot snapshot, DisplayMode mode, TimeSpan now)
    {
        var source = snapshot.Status == "合成联调" ? "合成模拟" : snapshot.Demo != null ? "模拟" : snapshot.Session!.Source == TableSourceKind.AkagiLog ? "Akagi 日志" : "Steam 视觉";
        var state = snapshot.Position;
        var alerts = string.Join(" ", Seats.Where((_, i) => Riichi(state, i) == true).Select(x => x + "立直"));
        if (snapshot.Turn is not { } turn || state == null)
            return new(snapshot.Demo == null ? Join(source, "已同步", "等待决策", alerts)
                : Join(snapshot.Demo.Mode == "other" ? "对手回合" : "等待决策", alerts) + "　/ 模拟");

        var detail = mode == DisplayMode.Detailed;
        var header = Join(detail ? AdvicePanel.ContextFor(state) : null, source, "已同步", turn.IsResponse ? "应答" : "自己回合", alerts,
            snapshot.Split(now) ? "建议分歧" : null);
        string ActionText(GameAction a) => Describe(a, state);
        string? Side(string label, Suggestion? suggestion) =>
            suggestion == null ? null : Join(label, ActionText(suggestion.Action), suggestion.Reason);

        var primary = turn.Primary;
        var rows = turn.Candidates ?? [];
        var evidence = rows.FirstOrDefault(x => x.Action.Id == primary?.Action.Id);
        var origin = primary?.Source switch
        {
            AdviceSource.Cloud => "Codex", AdviceSource.Akagi => "Akagi", _ => "本地"
        };
        string Candidate(CandidateEvidence row)
        {
            var improvements = row.Improvements is { IsDefaultOrEmpty: false } tiles
                ? "进张 " + string.Join("、", tiles.Select(t => TileLabel.Describe(t.Tile).Name +
                    (t.Unseen is int n ? $"×{n}" : ""))) : null;
            return Join(row.Action.Id == primary?.Action.Id ? "首选" : "候选", ActionText(row.Action),
                Stats(row), improvements, row.PointsRange is { } points ? "打点 " + points : null,
                row.PlacementGoal is { } goal ? "顺位目标 " + goal : null, row.Reason) +
                (row == evidence || row.Risks == null ? "" : "\n" + Risk(state, row, true));
        }

        return new OverlayPanel(header, primary == null ? "等待建议" : Join("首选", ActionText(primary.Action), origin),
            primary?.Action.Move.Tile, Join(Stats(evidence), primary?.Reason),
            primary == null ? null : Risk(state, evidence, detail),
            turn.IsResponse ? "合法应答　" + string.Join(" / ", turn.Legal.Actions.Select(ActionText)) : null,
            detail ? Join(Side("Codex", turn.Codex), Side("Akagi", turn.Akagi),
                turn.ChoiceReason is { } reason ? "选择理由 " + reason : null) : null,
            detail ? rows.Select(Candidate).ToArray() : null)
            .Format(snapshot, turn, state, evidence, origin, alerts, detail, now);
    }
}
