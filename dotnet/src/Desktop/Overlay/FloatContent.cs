using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Overlay;

public sealed record FloatRisk(string Seat, string Text, string Color, string? Evidence)
{
    public string Bars => Color switch
    {
        "#88F3CE" => "", "#AFE8AF" => "▂", "#FFD587" => "▂▄", "#FFA395" => "▂▄▆", _ => ""
    };
}
public sealed record FloatCandidate(Tile? Tile, string Name, string Stats, FloatRisk Risk);
public sealed record FloatOut(Tile Tile, string Count);

public sealed partial record OverlayPanel
{
    public string Caption { get; init; } = Header;
    public string? ActionLabel { get; init; } = Primary;
    public string? Attribution { get; init; }
    public bool Response { get; init; }
    public string? Metrics { get; init; }
    public string? Alert { get; init; }
    public string? Split { get; init; }
    public string? Explanation { get; init; } = Summary;
    public string? Goal { get; init; }
    public FloatRisk[] Three { get; init; } = [];
    public FloatRisk? Upper => Three.ElementAtOrDefault(0);
    public FloatRisk? Across => Three.ElementAtOrDefault(1);
    public FloatRisk? Lower => Three.ElementAtOrDefault(2);
    public FloatOut[] Outs { get; init; } = [];
    public string OutLabel { get; init; } = "进张";
    public string? Watch { get; init; }
    public FloatCandidate[] Alternatives { get; init; } = [];

    private static string Label(GameAction action) => action.Kind == "discard" && action.Move.Tile != null
        ? "打出 " + TileLabel.Describe(action.Move.Tile).Name : AdvicePanel.Describe(action.Move);

    private static FloatRisk RiskFor(State state, CandidateEvidence? row, int seat)
    {
        var risk = row?.Risks is { IsDefault: false } list
            ? list.FirstOrDefault(r => (int)r.Seat == seat) : null;
        var color = risk?.Text switch
        {
            "现物" => "#88F3CE", "低" or "低危" or "低风险" => "#AFE8AF",
            "中" or "中危" or "中风险" => "#FFD587", "高" or "高危" or "高风险" => "#FFA395",
            _ => "#C1D7CF"
        };
        var flag = (Riichi(state, seat) ?? risk?.Riichi) == true ? "⚑ " : "";
        var evidence = Join(risk?.RiverEvidence, risk?.Estimate is { } estimate ? "估计 " + estimate : null);
        if (risk?.Brief is { } brief) evidence = brief;
        return new(flag + Seats[seat], risk?.Text ?? "未知", color,
            evidence.Length == 0 ? null : Seats[seat] + " · " + evidence);
    }

    private OverlayPanel Format(DisplaySnapshot snapshot, DisplayTurn turn, State state,
        CandidateEvidence? evidence, string origin, string alerts, bool detail, TimeSpan now)
    {
        var demo = snapshot.Demo;
        var response = turn.IsResponse;
        var caption = snapshot.Status == "合成联调" ? Join("合成模拟", response ? "应答" : "已同步") : demo == null ? Join(snapshot.Session!.Source == TableSourceKind.AkagiLog
            ? "Akagi 日志" : "Steam 视觉", response ? "应答" : "已同步")
            : (response ? "鸣牌示例" : $"{demo.HandLabel} · 第 {demo.TurnNumber} 巡") + "　/ 模拟";
        if (snapshot.IsPlayback && !response)
            caption = $"{state.RoundWind switch { "E" => "东", "S" => "南", "W" => "西", "N" => "北", _ => "？" }}{"？一二三四"[state.RoundNumber ?? 0]}局 · 第 {demo!.TurnNumber} 巡 / 模拟";
        var primary = turn.Primary;
        if (snapshot.IsPlayback && primary != null && primary == turn.Codex) origin = "Codex";
        var label = primary == null ? "等待建议" : Label(primary.Action);
        var tile = Tile;
        if (response)
        {
            var offers = turn.Legal.Actions.Select(a => a.Move)
                .Where(m => m.Tile != null && m.Target != null && m.Target != state.Self)
                .Select(m => (m.Tile, m.Target)).Distinct().ToArray();
            if (offers.Length == 1)
            {
                tile = offers[0].Tile;
                var seat = (state.Self - offers[0].Target!.Value + 4) % 4 - 1;
                label = $"{Seats[seat]}打出{TileLabel.Describe(tile).Name} · " +
                    (primary == null ? label : "建议" + label);
            }
        }

        var watch = Enumerable.Range(0, 3).FirstOrDefault(i => Riichi(state, i) == true);
        var split = snapshot.Split(now);
        var metrics = Stats(evidence);
        if (evidence?.Improvements is { IsDefaultOrEmpty: false } outs)
        {
            var kinds = outs.Select(i => i.Tile.Code).Distinct().Count();
            metrics = Join(Stats(evidence with { UnseenUpper = null }), $"{kinds} 种" +
                (evidence.UnseenUpper is int count ? $" ≤ {count} 张" : ""));
        }
        var alternatives = detail && !response && primary != null
            ? (turn.Candidates ?? []).Where(c => !DisplayTurn.SameMove(c.Action, primary.Action))
                // The prototype reserves two rows. Keep the provider's order without ranking unknowns.
                .Take(2)
                .Select(c => new FloatCandidate(c.Action.Move.Tile,
                    c.Action.Kind == "discard" ? TileLabel.Describe(c.Action.Move.Tile).Name : Label(c.Action),
                    Stats(c), RiskFor(state, c, watch))).ToArray() : [];
        return this with
        {
            Header = demo == null ? Header : caption,
            Caption = caption, Response = response, Tile = tile, ActionLabel = label,
            Attribution = primary == null ? null : origin + " 判断" + (demo == null ? "" : " · 模拟"),
            Alert = alerts, Metrics = metrics,
            Three = response || primary == null ? [] : Enumerable.Range(0, 3)
                .Select(i => RiskFor(state, evidence, i)).ToArray(),
            Split = split ? $"分歧 · Akagi {Describe(turn.Akagi!.Action, state)} → Codex {Describe(turn.Codex!.Action, state)}" : null,
            Explanation = detail ? Join(primary?.Reason,
                turn.ChoiceReason != primary?.Reason ? turn.ChoiceReason : null) : null,
            Goal = detail ? Join(evidence?.PlacementGoal, evidence?.PointsRange) : null,
            OutLabel = evidence?.Shanten == 0 ? "待牌" : "进张",
            Outs = detail && evidence?.Improvements is { IsDefault: false } tiles
                ? tiles.Select(i => new FloatOut(i.Tile, i.Unseen is int n ? $"×{n}" : "")).ToArray() : [],
            Watch = alternatives.Length > 0 ? Seats[watch] + "风险" : null,
            Alternatives = alternatives
        };
    }
}
