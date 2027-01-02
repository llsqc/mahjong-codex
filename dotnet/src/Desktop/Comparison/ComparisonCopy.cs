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
            true => "你已立直。如果这次放弃荣和，就会进入立直振听，本局不能再荣和。",
            false => "如果这次放弃荣和，在你下次摸牌前就不能再荣和。这段状态称为临时振听。",
            null => "如果这次放弃荣和，你会进入振听。由于无法确认你是否已立直，也无法判断振听会持续多久。"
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
                if (calls is ["碰"] && closed) return "如果这次不碰，就能保留门前状态。";
                return $"过牌就放弃了这次{string.Join("、", calls)}的机会" +
                    (closed ? "，手牌仍保持门前状态。" : "。");
            case "chi" or "pon" or "daiminkan":
                var call = action.Kind switch { "chi" => "吃", "pon" => "碰", _ => "大明杠" };
                if (action.Kind == "pon")
                    return missed + $"碰{name}可以凑成一副刻子" + (closed ? "，但会失去门前状态。" : "。");
                return missed + $"{call}{name}后，" + (closed ? "手牌将失去门前状态。" : "手牌将增加一组明副露。");
            case "ankan": return "暗杠不会改变手牌的门前状态。";
            case "kakan": return $"加杠会把已经碰出的{name}补成杠。";
            case "riichi" when closed && (state.Riichi?[state.Self]) != true && facts?.Shanten is null or 0:
                return "立直后通常要摸切，不能再随意调整手牌。";
            case "discard" when facts?.Shanten == 0 && closed && (state.Riichi?[state.Self]) == false &&
                legal.Actions.Any(a => a.Kind == "riichi" && a.Move.Tile == move.Tile &&
                    a.Move.Tsumogiri == move.Tsumogiri):
                return "如果想保留调整手牌的余地，可以选择默听。";
            default: return "";
        }
    }

    // Only compare the two alternatives published together in this decision.
    private static ComparisonRow? Alternative(ComparisonModel model)
    {
        if (!model.ShowSplit || model.CloudMove is not { } cloud || model.ReferenceMove is not { } reference)
            return null;
        return cloud.Primary ? reference : reference.Primary ? cloud : null;
    }

    private static string Outcome(ComparisonRow row, bool trial)
    {
        var shape = row.Facts?.Shanten switch
        {
            0 => "能听牌", >= 1 and int n => $"是{Shape(n)}", _ => ""
        };
        var kind = row.Facts?.Shanten == 0 ? "待牌" : "有效进张";
        var count = row.Facts?.UnseenUpper is >= 0 and int upper ? $"未见的{kind}最多有{upper}张" : "";
        if (shape == "" && count == "") return "";
        var prefix = trial ? $"如果改为{row.Play}，" + (shape.Length == 0 ? "" : "手牌") : $"{row.Play}后";
        return prefix + shape + (shape.Length > 0 && count.Length > 0 ? "，" : "") + count + "。";
    }

    private static string? Difference(ComparisonRow row, ComparisonRow other)
    {
        if (row.Tile == other.Tile || row.Facts?.Shanten is not (>= 0 and int x) ||
            other.Facts?.Shanten is not (>= 0 and int y)) return null;
        if (x != y)
        {
            var nearer = x < y ? row : other;
            var farther = x < y ? other : row;
            return x == 0 || y == 0
                ? $"{nearer.Play}后能听牌，{farther.Play}后还是{Shape(Math.Max(x, y))}。"
                : $"{nearer.Play}后是{Shape(Math.Min(x, y))}，比{farther.Play}更接近听牌。";
        }
        var same = x == 0 ? $"{row.Play}和{other.Play}后都能听牌" : $"{row.Play}和{other.Play}都是{Shape(x)}";
        if (row.Facts.UnseenUpper is not (>= 0 and int a) || other.Facts.UnseenUpper is not (>= 0 and int b))
            return same + "。";
        if (a == b) return same + "，进张上限也相同。";
        return $"{same}，但{(a > b ? row : other).Play}的进张上限多{Math.Abs(a-b)}张。";
    }

    private static string Threats(ComparisonRow row)
    {
        var threats = row.Risks.Where(r => r.Declared == true || r.Level == "高危").ToArray();
        if (row.Tile != null && threats.Length == 2 && threats.All(r => r.Declared == true) &&
            threats.FirstOrDefault(r => r.Level == "现物") is { } safe &&
            threats.FirstOrDefault(r => r.Level == "高危") is { } danger)
        {
            var tile = TileLabel.Describe(row.Tile).Name;
            return $"{safe.Seat}和{danger.Seat}都已立直。{tile}是{safe.Seat}的现物，" +
                $"但系统估计打{tile}向{danger.Seat}放铳的风险仍然较高。";
        }
        if (row.Tile != null && threats.Length == 2 && threats.All(r => r.Declared == true && r.Level == "高危"))
            return $"系统估计打出{TileLabel.Describe(row.Tile).Name}时，向已立直的{threats[0].Seat}和{threats[1].Seat}放铳的风险都较高。";
        return string.Concat(threats.Select(r => r.Safety));
    }

    public static string Explain(ComparisonModel model)
    {
        if (model.Focus is not { } row) return "本巡尚未收到可用的建议。";
        var facts = "";
        if (row.IsDiscard)
        {
            var other = Alternative(model);
            facts = other?.IsDiscard == true ? Difference(row, other) ?? "" : "";
            if (facts.Length == 0) facts = Outcome(row, model.Trial);
        }
        var summary = Threats(row) + facts + row.Effect + LockedWait(model);
        if (summary.Length > 0) return summary;
        if (Reason(model) is { } reason) return reason;
        var more = (!string.IsNullOrWhiteSpace(row.Facts?.PointsRange),
                    !string.IsNullOrWhiteSpace(row.Facts?.PlacementGoal)) switch
        {
            (true, true) => "打点和顺位", (true, false) => "打点", (false, true) => "顺位", _ => ""
        };
        if (more.Length != 0) return $"点“查看牌理”可查看这项操作的{more}信息。";
        if (model.Trial)
        {
            var reset = model.Commands.ResetTrial?.CanExecute(null) == true && model.Rows.Any(r => r.Primary);
            var another = row.Selection.Action.Kind == "discard" && model.Rows.Any(r =>
                !r.Selected && !r.Primary && r.Selection.Action.Kind == "discard" &&
                model.Commands.SelectTrial?.CanExecute(r.Selection) == true);
            return "暂时没有这项操作的分析数据。" + ((reset, another) switch
            {
                (true, true) => "你可以返回首选，或试打其他候选牌。",
                (true, false) => "你可以返回首选。",
                (false, true) => "你可以试打其他候选牌。",
                _ => ""
            });
        }
        if (model.ShowSplit && model.CloudMove?.Tile != model.ReferenceMove?.Tile)
            return "目前只能确认两方的建议不同，现有数据不足以判断哪种打法更合适。";
        return "";
    }

    private static string Numbers(ComparisonRow row)
    {
        var facts = row.Facts!;
        if (facts.Shanten == 0) return row.Play + "后能听牌" +
            (facts.UnseenUpper is >= 0 and int waits ? $"，未见的待牌最多有{waits}张。" : "。");
        var kinds = facts.Improvements is { IsDefault: false } items ? $"{items.Length}种有效进张" : "";
        if (facts.UnseenUpper is not (>= 0 and int count)) return $"{row.Play}后是{Shape(facts.Shanten!.Value)}。";
        return kinds.Length > 0 ? $"{row.Play}有{kinds}，最多{count}张。" : $"{row.Play}的进张上限为{count}张。";
    }

    private static string SameTile(string label, bool? first, bool? second) =>
        first == null || second == null
            ? $"双方都建议打出{label}，但缺少手切或摸切信息，无法比较出牌方式。"
            : $"双方都选择了{label}，出牌方式不同。";

    public static string Compare(ComparisonModel model)
    {
        if (Alternative(model) is not { } other || model.Focus is not { } row) return "";
        if (row.IsDiscard && other.IsDiscard)
        {
            if (row.Tile == other.Tile && row.Selection.Action.Kind == other.Selection.Action.Kind)
                return SameTile(row.ShortLabel, row.Selection.Action.Move.Tsumogiri, other.Selection.Action.Move.Tsumogiri);
            // The same discard may be offered with or without a declaration.
            // In that case the consequence is more useful than duplicate counts.
            if (row.Tile == other.Tile && row.Selection.Action.Move.Tsumogiri == other.Selection.Action.Move.Tsumogiri)
                return row.Effect.Length > 0 && other.Effect.Length > 0 ? other.Effect :
                    "现有信息不足以比较立直和默听。";
            if (row.Facts?.Shanten is >= 0 and int x && other.Facts?.Shanten is >= 0 and int y)
            {
                string description;
                if (x != y)
                    description = Outcome(row, false) + Outcome(other, false) + "两种打法的向听数不同，不能直接比较进张上限。";
                else if (row.Facts.UnseenUpper is >= 0 && other.Facts.UnseenUpper is >= 0)
                    description = "按整手牌计算，" + Numbers(row) + Numbers(other);
                else
                    description = "缺少完整的进张数据，无法比较两种打法的进张上限。";
                return description + other.Effect + Threats(other);
            }
            if (row.Facts?.Shanten != null || other.Facts?.Shanten != null)
                return $"缺少{(row.Facts?.Shanten == null ? row : other).Play}后的向听数，无法比较两种打法的进张上限。";
        }
        if (other.Selection.Action.Kind == "ron" && row.Effect.Length > 0)
            return "如果选择荣和，本局就此结束。";
        if (other.Effect.Length > 0 && !model.Explanation.Contains(other.Effect)) return other.Effect;
        return model.Explanation.StartsWith("目前只能确认") ? "" : "现有数据不足以判断哪种打法更合适。";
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

    public static (string Safety, string Basis) Risk(string seat, bool? ready, GameAction? action, SeatRisk? risk, State state, int index)
    {
        if (action is not { Kind: "discard" or "riichi", Move.Tile: { } tile }) return ("", "");
        var name = TileLabel.Describe(tile).Name;
        var intro = ready == true ? $"{seat}已立直，" : "";
        var evidence = risk?.RiverEvidence;
        var safe = risk?.Text == "现物";
        var level = risk?.Text switch { "高危" => "较高", "中危" => "中等", "低危" => "较低", _ => null };
        var family = tile.Base[0] == '5' ? TileLabel.Describe(new Tile(tile.Base)).Name + "（含赤五）" : name;
        var safety = safe ? $"{intro}{name}是{seat}的现物。" :
            level != null ? $"{intro}如果打出{name}，系统估计你向{seat}放铳的风险{(level == "中等" ? "为" : "")}{level}。" :
                $"{intro}目前无法判断打出{name}时向{seat}放铳的风险。";
        // The exact defence fact and the model's estimate are separate signals.
        var oneDiscard = state.Discards[index].Count(d => d.Tile.Base == tile.Base) == 1 &&
            state.Discards[index].Any(d => d.Tile == tile);
        var basis = evidence switch
        {
            { } s when safe && s.Contains("该家曾舍同种牌") =>
                oneDiscard ? $"{seat}已经打过一张{name}。" : $"{seat}此前打出过与{name}同种的牌。",
            { } s when safe && s.Contains("该家立直后同种牌已通过") =>
                $"{seat}立直后，已经有人打出过与{name}同种的牌，{seat}当时没有荣和。",
            { } s when !safe && s.Contains("未确认现物") => $"目前还不能确认{name}是{seat}的现物。",
            _ => ""
        };
        if (evidence != null && System.Text.RegularExpressions.Regex.Match(evidence,
            @"同种牌已知可见([0-4])张（含手牌）") is { Success: true } count)
            basis += count.Groups[1].Value == "2" && oneDiscard && state.Hand.Count(t => t?.Base == tile.Base) == 1 &&
                state.Hand.Contains(tile) && safe && evidence.Contains("该家曾舍同种牌")
                ? $"算上你手里的这张，一共能看到两张{name}。"
                : $"算上你手里的牌，目前能看到{count.Groups[1].Value}张{family}。";
        if (!safe && level != null && risk?.Estimate?.Contains("中张无筋") == true)
            basis += $"{name}是无筋中张，系统估计风险时已考虑这一点。";
        return (safety, basis);
    }
}
