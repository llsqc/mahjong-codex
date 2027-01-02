using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Comparison;

// All inputs have passed DisplaySnapshot.ForView and the per-action ambiguity check.
internal static class ComparisonCopy
{
    private static string Shape(int n) => n switch
    {
        -1 => "和牌", 0 => "听牌", >= 1 and <= 8 => "一二三四五六七八"[n - 1] + "向听",
        _ => $"{n}向听"
    };

    public static string Explain(ComparisonModel model)
    {
        if (model.Focus is not { } row) return "本巡尚未收到可用的建议。";
        var result = row.Facts?.Shanten is int n ? $"为{Shape(n)}" : "";
        if (row.Facts?.UnseenUpper is >= 0 and int count)
            result += (result.Length > 0 ? "，" : "") + $"最多还有{count}张有效进张";
        var facts = result.Length > 0 ? $"{row.Play}后{result}。" : "";
        var risk = string.Concat(row.Risks.Where(r => r.Declared == true || r.Level == "高危")
            .Select(r => r.Safety));
        if (facts.Length + risk.Length > 0) return facts + risk;
        if (Reason(model) is { } reason) return reason;
        if (model.Focus.Facts is { PointsRange.Length: > 0 } or { PlacementGoal.Length: > 0 })
            return "可展开查看这项操作的打点或顺位信息。";
        if (model.Trial) return "尚无这项试打的分析数据。";
        if (model.ShowSplit && model.CloudMove?.Tile != model.ReferenceMove?.Tile)
            return "两方建议不同，目前没有足够的信息比较这两种打法。";
        return "";
    }

    public static string Compare(ComparisonModel model)
    {
        if (!model.ShowSplit || model.CloudMove is not { } c || model.ReferenceMove is not { } a) return "";
        if (c.Selection.Action.Kind == "discard" && a.Selection.Action.Kind == "discard")
        {
            if (a.Tile == c.Tile)
                return c.Selection.Action.Move.Tsumogiri == null || a.Selection.Action.Move.Tsumogiri == null
                    ? $"双方都选择了{c.ShortLabel}，无法比较出牌方式。" : $"双方选择了{c.ShortLabel}，出牌方式不同。";
            if (c.Facts?.Shanten is int x && a.Facts?.Shanten is int y)
            {
                var shape = x == y ? $"两种打法都是{Shape(x)}。" : $"{c.Play}后为{Shape(x)}，{a.Play}后为{Shape(y)}。";
                if (c.Facts.UnseenUpper is >= 0 and int p && a.Facts.UnseenUpper is >= 0 and int q)
                    shape += p == q ? "两种打法的进张上限相同。" :
                        $"{(p > q ? c : a).Play}的进张上限比{(p > q ? a : c).Play}多{Math.Abs(p - q)}张。";
                var other = c.Primary ? a : c;
                return shape + string.Concat(other.Risks.Where(r => r.Declared == true || r.Level == "高危").Select(r => r.Safety));
            }
        }
        return model.Focus?.Facts == null && Reason(model) == null && model.Explanation.Length > 0
            ? "" : "目前没有足够的信息比较这两种打法。";
    }

    private static string? Reason(ComparisonModel model)
    {
        var reason = model.Note.Trim().TrimEnd('。');
        if (reason is "" or "未知" or "Akagi 模型参考" or "比较进张" or "参考") return null;
        // Decision.Evidence may supply the identical, verified ukeire fact as a reason.
        if (model.Focus?.Facts is { Shanten: int shanten, UnseenUpper: int count } &&
            reason == $"舍牌后向听数为{shanten}，改善牌中未见{count}张（含他家暗手等）") return null;
        return reason + "。";
    }

    public static string Detail(ComparisonModel model)
    {
        if (model.Focus is not { } row) return "";
        var parts = new List<string>();
        if (row.Facts?.PointsRange is { Length: > 0 } points) parts.Add($"打点范围为{points}。");
        if (row.Facts?.PlacementGoal is { Length: > 0 } goal) parts.Add($"顺位目标为{goal}。");
        if (Reason(model) is { } reason && !model.Explanation.Contains(reason) && !model.Comparison.Contains(reason))
            parts.Add(reason);
        return string.Concat(parts);
    }

    public static (string Safety, string Basis) Risk(string seat, bool? ready, GameAction? action, SeatRisk? risk)
    {
        if (action is not { Kind: "discard" or "riichi", Move.Tile: { } tile }) return ("", "");
        var name = TileLabel.Describe(tile).Name;
        var intro = ready == true ? $"{seat}已立直，" : "";
        var evidence = risk?.RiverEvidence;
        var safe = risk?.Text == "现物";
        var level = risk?.Text switch { "高危" => "较高", "中危" => "中等", "低危" => "较低", _ => null };
        var safety = safe ? $"{intro}{name}是{seat}的现物。" :
            level != null ? $"{intro}系统估计打出{name}时向{seat}放铳的风险{level}。" :
                $"{intro}目前无法判断打出{name}时向{seat}放铳的风险。";
        // The exact defence fact and the model's estimate are separate signals.
        var basis = evidence switch
        {
            { } s when safe && s.Contains("该家曾舍同种牌") => $"{seat}此前打出过与{name}同种的牌。",
            { } s when safe && s.Contains("该家立直后同种牌已通过") =>
                $"{seat}立直后，已有同种牌通过，未被{seat}荣和。",
            { } s when !safe && s.Contains("未确认现物") => $"{name}尚未确认为{seat}的现物。",
            _ => ""
        };
        if (evidence != null && System.Text.RegularExpressions.Regex.Match(evidence,
            @"同种牌已知可见([0-4])张（含手牌）") is { Success: true } count)
            basis += $"计入手牌，与{name}同种的牌已知可见{count.Groups[1].Value}张。";
        if (!safe && level != null && risk?.Estimate?.Contains("中张无筋") == true)
            basis += $"{name}是无筋中张，系统估计风险时已考虑这一点。";
        return (safety, basis);
    }
}
