using MahjongCodex.Desktop.Theme;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.Desktop.MainPanel;

public sealed partial class PanelModel
{
    // Width is in WPF logical pixels, independent of monitor scale.
    public double PageWidth { get; private set; } = 1040;
    public bool Narrow { get; private set; }
    public double TableHeight => 141 + Math.Min(93, PageWidth * .082);
    public double TileRowWidth => Math.Min(986, PageWidth * .865);
    public double HeadSize => Narrow ? 23 : 30;
    public double RoundSize => Narrow ? 21 : 28;
    public double BrandSize => Narrow ? 18 : 21;

    private void ResizePage(double width)
    {
        double page = Math.Clamp(width * .93, 260, 1140);
        if (PageWidth == page && Narrow == (width <= 820)) return;
        PageWidth = page;
        Narrow = width <= 820;
        Changed();
    }

    private DemoStatus? Demo => current.Demo;
    public bool IsDemo => Demo != null;
    private bool Synthetic => !IsDemo && Slots.Playback != null && Commands.ConfirmTarget == null && Commands.DemoCommand == null;
    public bool Managed { get; init; }
    public bool ShowHeader => !Managed;
    public bool ShowConnection => !Managed && !IsDemo && !Synthetic;
    public bool Other => Demo?.Mode == "other";
    public bool Call => Demo?.Mode == "call";
    public bool Self => Demo?.Mode == "self";
    public bool ShowBoard => HasPosition && !Call;
    public bool ShowDecision => HasTurn && !Call;
    public bool ShowFallback => ShowDecision && !HasComparison;
    public bool ShowMatrix => ShowDecision && HasComparison;
    // Older hosts without the comparison control still need the local action list.
    public bool SeparateActions => !ShowMatrix || Slots.Comparison is not Comparison.ComparisonView;
    public bool ShowProcess => ShowDecision && SeparateActions;
    public bool ShowActions => CanTry && SeparateActions;
    public bool CanTry => HasTurn && CanSelect && !Exercise;
    public bool Exercise => Call && Demo?.Exercise != null;
    public string ExerciseTitle => Demo?.Exercise switch { "pon" => "若选择碰", "daiminkan" => "若选择杠", _ => "若选择吃" };
    public IEnumerable<PanelTile> ExerciseTiles => !Exercise || Options.FirstOrDefault()?.Selection.Action.Move is not { } move
        ? [] : move.Consumed.Append(move.Tile!).OrderBy(t => t.Base)
            .Select(t => new PanelTile(t, false, TileMark.None));
    public IEnumerable<PanelOption> ExerciseOptions => Options
        .Where(o => o.Selection.Action.Kind == Demo?.Exercise || o.Selection.Action.Kind == "pass")
        .Select(o => o with { Label = o.Selection.Action.Kind == "pass" ? "模拟过" : "模拟" + ExerciseTitle[^1] });
    public string ExerciseResult => current.Trial is { } t ? "已模拟" +
        (t.Action.Kind == "pass" ? "过" : ExerciseTitle[^1].ToString()) + " · 不改变原牌谱" : "";
    public bool ShowCallOptions => Call && HasTurn;
    public PanelTile? OfferedTile => ShowCallOptions &&
        Options.Select(o => o.Selection.Action.Move.Tile).FirstOrDefault(t => t != null) is { } tile
        ? new(tile, false, TileMark.None) : null;
    public bool HasOffer => OfferedTile != null;
    public bool ReadOnlyCall => ShowCallOptions && !CanSelect;

    public string Badge => IsDemo ? "离线演示" : Synthetic ? "合成联调" : Sync;
    public string OverlayLabel => $"▣  悬浮窗 · {current.Preferences?.ToggleLayoutKey ?? "V"}";
    public string PlayLabel => Demo?.Playing == true ? "Ⅱ  暂停" : "▶ 自动轮转";
    public string PlaybackState => IsDemo ? Demo?.Playing == true ? "自动轮转中" : "已暂停" : "";
    public string Footer => IsDemo ? "合成牌例 · 仅供界面预览，未连接游戏或模型" : Synthetic ? $"合成日志 · 模拟建议 · {Status}" : Status;
    public string Timing => IsDemo ? "模拟耗时未知" : "耗时未知";
    public string Process => Primary?.Source == Domain.AdviceSource.Akagi && Reason == "Akagi 模型参考" ? "本巡仅收到 Akagi 的动作建议。" : IsDemo ? Demo?.Explanation ?? Reason ?? "暂无模拟说明" : Turn?.ChoiceReason ?? Reason ?? "暂无说明";
    public string CallAdvice => Exercise && Primary?.Action.Kind == "pass" ? "建议过" : ShowCallOptions ? Recommendation : "暂无已核验的鸣牌机会";
    public string Wind => current.Position is { Dealer: int dealer } p
        ? "东南西北"[(p.Self - dealer + 4) % 4].ToString() : "？";
    public string Round => current.Position is { } p
        ? (p.RoundWind switch { "E" => "东", "S" => "南", "W" => "西", "N" => "北", _ => "？" })
            + "？一二三四"[p.RoundNumber ?? 0] + "局" : "";
    public string Honba => (current.Position?.Honba?.ToString() ?? "？") + " 本场";
    public string TurnLabel => Managed ? "" : Demo is { TurnNumber: > 0 } d ? $"第 {d.TurnNumber} 巡" : "巡目未知";
    public string Score => current.Position is { } p
        ? p.Scores[p.Self]?.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) ?? "未知" : "";
    public string TableInfo
    {
        get
        {
            var format = current.Position?.MatchFormat switch
            {
                "east_only" => "东风战", "hanchan" => "半庄战", _ => "赛制未知"
            };
            var draw = !Other && current.Position?.Draw is { } tile ? "　·　摸入" + TileLabel.Describe(tile).Name : "";
            return $"{format}　·　自风{Wind}{draw}";
        }
    }
    public string Legend => Call ? "独立鸣牌练习" : Other ? "对手回合" : Tiles.Any(t => t.Mark == TileMark.Primary)
        ? HasTrial ? "◆ 首选　◇ 对比" : "◆　建议舍牌" : IsDemo ? "离线演示" : Status;
    public bool Alert => Warning.Length > 0;
    public string Summary => Alert ? Warning : Turn?.IsResponse == true ? "鸣牌机会" : HasTurn || Other ? "普通巡" : "等待决策";
    public string LayoutHint => Managed ? (current.Position?.Remaining is int left ? $"余 {left} 张" : "") : current.Preferences?.Layout == BaseLayout.Detailed
        ? "普通巡详细" : "普通巡紧凑 · 关键事件自动展开";
    public string Placement
    {
        get
        {
            if (current.Position is not { } p || p.Scores.Any(s => s == null)) return "顺位未知";
            var mine = p.Scores[p.Self]!.Value;
            var above = p.Scores.Where(s => s > mine).ToArray();
            if (p.Scores.Count(s => s == mine) > 1) return "同分，顺位待定";
            if (above.Length == 0) return "暂列第1";
            var target = above.Distinct().Count() == above.Length ? "上一名" : "上一档分数";
            var gap = (above.Min()!.Value - (long)mine).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            return $"暂列第{above.Length + 1}，距{target}还差{gap}点";
        }
    }
    public string Points => HasTrial ? "" : Other ? "对手回合" : Primary is { } best && Turn?.Candidates is { IsDefault: false } rows &&
        rows.Count(c => c.Action.Id == best.Action.Id) == 1 &&
        rows.FirstOrDefault(c => c.Action.Id == best.Action.Id && DisplayTurn.SameMove(c.Action, best.Action))?.PointsRange is { } range
        ? "预估打点 " + range : Managed ? "" : "打点未知";

    public TrialSelection? TileSelection(PanelTile tile) => Options.FirstOrDefault(o =>
        o.Selection.Action.Move is { Kind: "discard", Tsumogiri: bool drawn } move &&
        drawn == tile.Draw && move.Tile == tile.Tile)?.Selection;
}
