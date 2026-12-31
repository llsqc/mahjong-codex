using System.Collections.Immutable;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Strategy;
using MahjongCodex.Tiles;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Decision;

public static class Evidence
{
    internal static Fact Make(int actor, Action action, string text, string precision = "exact") =>
        Fact.FromJson(JsonSerializer.Serialize(new { actor, action_id = action.Id, precision, text }));

    internal static Dictionary<string, Fact> Collect(TableSnapshot turn, IRules rules, Endgame? goal,
        CancellationToken token)
    {
        var s = turn.State!;
        var actions = turn.Legal!.Actions;
        var defense = Defense.Facts(s, actions, turn.Prefix, token);
        var facts = defense.Where(p => p.Key.StartsWith("defense.", StringComparison.Ordinal)).ToDictionary();
        var math = new TileMath();
        Score? ronScore = null;
        var efficiency = math.ForDiscards(s, actions);
        foreach (var a in actions)
        {
            token.ThrowIfCancellationRequested();
            if (efficiency.TryGetValue(a.Id, out var e))
                facts["ukeire." + a.Id] = Make(s.Self, a,
                    $"舍牌后向听数为{e.Shanten.Minimum}，改善牌中未见{e.Improvements.Sum(i => i.Unseen)}张（含他家暗手等）。");
            if (Special(s, a, actions, e, math) is string text)
                facts["special." + a.Id] = Make(s.Self, a, text);
            if (a.Kind is "ron" or "tsumo" && rules.Evaluate(s, a, turn.Prefix) is Score score)
            {
                if (a.Kind == "ron") ronScore = score;
                facts["score." + a.Id] = Make(s.Self, a, $"单家和牌收入{score.Deltas[s.Self]}点（不含供托）。");
            }
        }
        goal?.Append(turn, efficiency, defense, facts, ronScore);
        return facts;
    }

    private static string? Special(State s, Action a, ImmutableArray<Action> actions, Efficiency? shape, TileMath math)
    {
        var m = a.Move;
        bool closed = s.Melds[s.Self].All(g => g.Kind == "ankan");
        var locked = s.Riichi?[s.Self];
        var ron = actions.FirstOrDefault(x => x.Kind == "ron");
        string missed = locked switch
        {
            true => "放弃荣和后立直振听，本局不能再荣和。",
            false => "放弃荣和后临时振听，自己下次摸牌前不能荣和。",
            _ => "放弃本次荣和，振听期限未确认。"
        };
        string tiles = string.Join("、", m.Consumed.Select(t => t.Code));
        if (a.Kind == "ankan") return $"用{tiles}暗杠，不改变门前状态。";
        if (a.Kind == "kakan") return $"用手中{m.Tile!.Code}给原碰（{tiles}）加杠。";
        Dictionary<string, string> calls = new() { ["chi"] = "吃", ["pon"] = "碰", ["daiminkan"] = "大明杠" };
        if (calls.TryGetValue(a.Kind, out var name))
            return $"用{tiles}{name}座位{m.Target}的{m.Tile!.Code}，" + (closed ? "失去门前状态。" : "增加一组明副露。") +
                (ron != null && ron.Move.Target == m.Target && ron.Move.Tile == m.Tile ? missed : "");
        if (a.Kind == "pass")
        {
            if (ron != null) return "过牌。" + missed;
            string Names(Dictionary<string, string> options) =>
                string.Join("、", options.Where(p => actions.Any(x => x.Kind == p.Key)).Select(p => p.Value));
            string names = Names(calls);
            if (names.Length > 0) return $"过牌放弃本次{names}，" + (closed ? "保留门前状态。" : "不增加明副露。");
            names = Names(new() { ["ankan"] = "暗杠", ["kakan"] = "加杠", ["tsumo"] = "自摸", ["riichi"] = "立直" });
            return names.Length == 0 ? null : $"过牌跳过本次{names}选项。";
        }
        if (!closed || locked != false || shape?.Shanten.Minimum != 0 ||
            !actions.Any(x => x.Kind == (a.Kind == "riichi" ? "discard" : "riichi") &&
                x.Move.Tile == m.Tile && x.Move.Tsumogiri == m.Tsumogiri)) return null;
        string text = $"{(m.Tsumogiri == true ? "摸切" : "手切")}{m.Tile!.Code}可选立直或默听。" +
            (a.Kind == "riichi" ? "选择立直，之后换牌受限。" : "选择默听，保留换牌空间，未确认和牌役。");
        var hand = s.Hand.Remove(m.Tile).Cast<Tile>().ToImmutableArray();
        foreach (var t in s.Discards[s.Self].Select(d => d.Tile).Prepend(m.Tile))
            if (math.Calculate(hand.Add(t), s.Melds[s.Self].Length).Minimum == -1)
                return text + $"自舍{t.Code}命中待牌，当前振听不能荣和。";
        return text;
    }

    internal static string Local(Action a, Dictionary<string, Fact>? facts)
    {
        foreach (var prefix in new[] { "special.", "ukeire.", "score." })
            if (facts?.TryGetValue(prefix + a.Id, out var f) == true) return f.Text;
        return a.Kind is "discard" or "riichi"
            ? $"本轮可合法{(a.Kind == "riichi" ? "立直并" : "")}打出{a.Move.Tile!.Code}。"
            : "该动作已通过本轮合法性检查。";
    }

    public static Answer? Verify(Request request, Answer answer)
    {
        try { return Check(request, answer, null); }
        catch (ContractException) { return null; }
    }

    internal static Answer Check(Request request, Answer answer, Dictionary<string, Fact>? trusted)
    {
        request.ValidateAnswer(answer);
        var a = request.Actions.Single(x => x.Id == answer.ActionId);
        var s = request.State;
        var rebuilt = Defense.Facts(s, [a], []).ToDictionary();
        var math = new TileMath();
        if (math.ForDiscards(s, [a]).TryGetValue(a.Id, out var e))
            rebuilt["ukeire." + a.Id] = Make(s.Self, a,
                $"舍牌后向听数为{e.Shanten.Minimum}，改善牌中未见{e.Improvements.Sum(i => i.Unseen)}张（含他家暗手等）。");
        if (Special(s, a, request.Actions, e, math) is string text)
            rebuilt["special." + a.Id] = Make(s.Self, a, text);
        if (trusted?.TryGetValue("score." + a.Id, out var score) == true) rebuilt["score." + a.Id] = score;
        var facts = rebuilt.Where(p => !p.Key.StartsWith("risk.", StringComparison.Ordinal) &&
            p.Value.Text.Length <= 80 && request.Facts.TryGetValue(p.Key, out var f) &&
            f.Text == p.Value.Text && f.Actor == p.Value.Actor && f.ActionId == a.Id && f.Precision == "exact")
            .ToDictionary(p => p.Key, p => p.Value.Text);
        Answer Repair(string[] ids, string reason) => Answer.FromJson(JsonSerializer.Serialize(new
        {
            decision_id = request.DecisionId, action_id = a.Id, fact_ids = ids, reason
        }));
        var cited = answer.FactIds.Where(facts.ContainsKey).ToArray();
        var efficiency = "ukeire." + a.Id;
        if (cited.Length > 1 && cited.Contains(efficiency))
        {
            string reason = $"{(a.Kind == "riichi" ? "立直" : "")}打出{a.Move.Tile!.Code}后{facts[efficiency][3..]}";
            foreach (var key in cited.Where(k => k != efficiency))
            {
                string clause = facts[key].Split('。').ElementAtOrDefault(1) ?? "";
                if (clause.EndsWith("未确认现物", StringComparison.Ordinal)) reason += clause + "，仍需防范荣和。";
                else if (clause.EndsWith("现物（该家曾舍同种牌）", StringComparison.Ordinal)) reason += clause + "，可防该家荣和。";
                else { reason = ""; break; }
            }
            if (reason.Length is > 0 and <= 80) return Repair(cited, reason);
        }
        var selected = cited.FirstOrDefault(k => facts[k] == answer.Reason) ?? cited.FirstOrDefault()
            ?? new[] { efficiency, "special." + a.Id, "score." + a.Id }.FirstOrDefault(facts.ContainsKey)
            ?? facts.Keys.Order(StringComparer.Ordinal).FirstOrDefault() ?? throw new ContractException("no_evidence");
        return Repair([selected], facts[selected]);
    }
}
