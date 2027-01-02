using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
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

    // Describe consequences of an offered action, never a model's intent.
    public static string Effect(State state, LegalActions legal, GameAction action, CandidateEvidence? facts)
    {
        var move = action.Move;
        var closed = state.Melds[state.Self].All(group => group.Kind == "ankan");
        var offeredRon = legal.Actions.Any(a => a.Kind == "ron" &&
            (action.Kind == "pass" || (a.Move.Tile == move.Tile && a.Move.Target == move.Target)));
        var missed = !offeredRon ? "" : state.Riichi?[state.Self] switch
        {
            true => "若放弃这次荣和，你将进入立直振听，本局无法再荣和。",
            false => "若放弃这次荣和，你将进入临时振听，自己下次摸牌前无法荣和。",
            null => "若放弃这次荣和，你将进入振听，持续时间尚未确认。"
        };
        var name = move.Tile == null ? "" : TileLabel.Describe(move.Tile).Name;
        switch (action.Kind)
        {
            case "pass":
                if (offeredRon) return missed;
                var calls = legal.Actions.Select(a => a.Kind switch
                {
                    "chi" => "吃", "pon" => "碰", "daiminkan" => "大明杠", _ => null
                }).Where(label => label != null).Distinct().ToArray();
                if (calls.Length == 0) return "";
                return $"过牌将放弃本次{string.Join("、", calls)}的机会，" +
                    (closed ? "保留门前状态。" : "不再增加明副露。");
            case "chi" or "pon" or "daiminkan":
                var call = action.Kind switch { "chi" => "吃", "pon" => "碰", _ => "大明杠" };
                return $"{call}{name}后，" + (closed ? "手牌将失去门前状态。" : "手牌将增加一组明副露。") + missed;
            case "ankan": return "暗杠不会改变手牌的门前状态。";
            case "kakan": return $"加杠会把已经碰出的{name}补成杠。";
            case "riichi": return "宣告立直后，换牌会受到限制。";
            case "discard" when facts?.Shanten == 0 && closed && (state.Riichi?[state.Self]) == false &&
                legal.Actions.Any(a => a.Kind == "riichi" && a.Move.Tile == move.Tile &&
                    a.Move.Tsumogiri == move.Tsumogiri):
                return "选择默听可以保留换牌空间。";
            default: return "";
        }
    }

    public static string Explain(ComparisonModel model)
    {
        if (model.Focus is not { } row) return "本巡尚未收到可用的建议。";
        var result = row.Facts?.Shanten is int n ? $"为{Shape(n)}" : "";
        if (row.Facts?.UnseenUpper is >= 0 and int count)
            result += (result.Length > 0 ? "，" : "") + $"最多还有{count}张有效进张";
        var facts = row.IsDiscard && result.Length > 0 ? $"{row.Play}后{result}。" : "";
        var risk = string.Concat(row.Risks.Where(r => r.Declared == true || r.Level == "高危")
            .Select(r => r.Safety));
        var summary = facts + row.Effect + LockedWait(model) + risk;
        if (summary.Length > 0) return summary;
        if (Reason(model) is { } reason) return reason;
        if (row.Facts is { PointsRange.Length: > 0 } or { PlacementGoal.Length: > 0 })
            return "可展开查看这项操作的打点或顺位信息。";
        if (model.Trial) return "尚无这项候选操作的分析数据。";
        if (model.ShowSplit && model.CloudMove?.Tile != model.ReferenceMove?.Tile)
            return "两方建议不同，目前没有足够的信息比较这两种打法。";
        return "";
    }

    public static string Compare(ComparisonModel model)
    {
        if (!model.ShowSplit || model.CloudMove is not { } c || model.ReferenceMove is not { } a) return "";
        var other = c.Primary ? a : c;
        if (c.IsDiscard && a.IsDiscard)
        {
            if (a.Tile == c.Tile && a.Selection.Action.Kind == c.Selection.Action.Kind)
                return c.Selection.Action.Move.Tsumogiri == null || a.Selection.Action.Move.Tsumogiri == null
                    ? $"双方都选择了{c.ShortLabel}，无法比较出牌方式。" : $"双方选择了{c.ShortLabel}，出牌方式不同。";
            if (c.Facts?.Shanten is int x && a.Facts?.Shanten is int y)
            {
                var shape = x == y ? $"两种打法都是{Shape(x)}。" : $"{c.Play}后为{Shape(x)}，{a.Play}后为{Shape(y)}。";
                if (x == y && c.Facts.UnseenUpper is >= 0 and int p && a.Facts.UnseenUpper is >= 0 and int q)
                    shape += p == q ? "两种打法的进张上限相同。" :
                        $"{(p > q ? c : a).Play}的进张上限比{(p > q ? a : c).Play}多{Math.Abs(p - q)}张。";
                return shape + other.Effect +
                    string.Concat(other.Risks.Where(r => r.Declared == true || r.Level == "高危").Select(r => r.Safety));
            }
        }
        if (other.Effect.Length > 0 && !model.Explanation.Contains(other.Effect))
            return other.Effect;
        return model.Focus?.Facts == null && Reason(model) == null && model.Explanation.Length > 0
            ? "" : "目前没有足够的信息比较这两种打法。";
    }

    private static string LockedWait(ComparisonModel model)
    {
        if (model.Focus?.IsDiscard != true || !model.Note.Contains("可选立直或默听。选择")) return "";
        var match = System.Text.RegularExpressions.Regex.Match(model.Note,
            @"自舍([0-9][mps]|[1-7]z)命中待牌，当前振听不能荣和。?$");
        if (!match.Success) return "";
        var tile = TileLabel.Describe(new Tile(match.Groups[1].Value)).Name;
        return $"你打出过的{tile}也是待牌，当前处于振听，无法荣和。";
    }

    private static string? Reason(ComparisonModel model)
    {
        var reason = model.Note.Trim().TrimEnd('。');
        if (reason is "" or "未知" or "Akagi 模型参考" or "比较进张" or "参考" or "该动作已通过本轮合法性检查" ||
            reason.StartsWith("本轮可合法")) return null;
        if (model.Focus is not { } row) return null;
        // Suppress verified facts already expressed in the current row. Never
        // transfer a different action's counts from the primary to a trial.
        if (row.Facts is { Shanten: int shanten, UnseenUpper: int count } &&
            reason == $"舍牌后向听数为{shanten}，改善牌中未见{count}张（含他家暗手等）") return null;
        if (row.IsDiscard && row.Effect.Length > 0 && reason.Contains("可选立直或默听。选择"))
            return reason.Contains("未确认和牌役") ? "目前尚未确认是否有役。" : null;
        if (row.Effect.Length > 0 && (reason.StartsWith("过牌。放弃") || reason.StartsWith("过牌放弃本次"))) return null;
        if (row.Effect.Length > 0 && reason.StartsWith("用") && (reason.Contains("座位") || reason.Contains("杠"))) return null;
        if (row.Tile is { } tile && row.IsDiscard)
        {
            foreach (var risk in row.Facts?.Risks is { IsDefault: false } risks ? risks : [])
            {
                if (risk.RiverEvidence is not { } raw) continue;
                if (reason == raw.TrimEnd('。')) return null;
                if (raw.Split('。').ElementAtOrDefault(1) is { Length: > 0 } clause &&
                    row.Facts is { Shanten: int n, UnseenUpper: int upper } &&
                    reason.StartsWith($"{(row.Selection.Action.Kind == "riichi" ? "立直" : "")}打出{tile.Code}后向听数为{n}，改善牌中未见{upper}张（含他家暗手等）。{clause}，"))
                    return null;
            }
        }
        return reason + "。";
    }

    public static string Detail(ComparisonModel model)
    {
        if (model.Focus is not { } row) return "";
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(row.Facts?.PointsRange)) parts.Add($"打点范围为{row.Facts.PointsRange}。");
        if (!string.IsNullOrWhiteSpace(row.Facts?.PlacementGoal)) parts.Add($"顺位目标为{row.Facts.PlacementGoal}。");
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
