using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;
using MahjongCodex.Strategy;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Decision;

// Only supplied, confirmed room rules and an explicit placement goal enable these facts.
public sealed record Endgame(string Goal, MatchRules Room)
{
    internal void Append(TableSnapshot turn, IReadOnlyDictionary<string, Efficiency> efficiency,
        IReadOnlyDictionary<string, Fact> defense, Dictionary<string, Fact> facts, Score? ronScore)
    {
        int limit = Goal switch { "争一" => 1, "保二" => 2, "避四" => 3, _ => 0 };
        var s = turn.State!;
        string phase = Match.Phase(s) switch
        {
            "regular" => "常规局", "last" => "预定末局", "extension" => "延长局", _ => ""
        };
        if (limit == 0 || phase == "" || s.Scores.Contains(null) ||
            Room.TieOrder is not { IsDefault: false } order || !order.Order().SequenceEqual([0, 1, 2, 3])) return;
        int me = s.Self;
        var ranking = order.OrderByDescending(i => s.Scores[i]).ToList();
        int rival = ranking.Where(i => i != me).ElementAt(limit - 1);
        var threats = Defense.Opponents(s, turn.Prefix).Where(p => p.Riichi == true).ToArray();
        var actions = turn.Legal!.Actions;
        var ron = actions.SingleOrDefault(a => a.Kind == "ron");
        foreach (var a in actions)
        {
            void Add(string id, string text, string precision = "exact", int? actor = null) =>
                facts[$"endgame.{id}.{a.Id}"] = Evidence.Make(actor ?? me, a, text, precision);
            if (a.Kind is "discard" or "riichi")
            {
                bool declare = a.Kind == "riichi";
                bool dama = actions.Any(x => x.Kind == "riichi" && x.Move.Tile == a.Move.Tile &&
                    x.Move.Tsumogiri == a.Move.Tsumogiri);
                string label = declare ? "立直成立交1000点后" : dama ? "默听" : "舍牌";
                var points = s.Scores.Select(x => (long)x!.Value).ToArray();
                if (declare) points[me] -= 1000;
                int after = order.OrderByDescending(i => points[i]).ToList().IndexOf(me) + 1;
                long gap = points[me] - points[rival];
                Add("standing", $"{phase}，{label}暂计{points[me]}点，按同分顺序第{after}，与座位{rival}差{gap:+0;-0;+0}点（未结算）。");
                string tile = a.Move.Tile!.Code;
                foreach (var p in threats)
                {
                    bool safe = p.Genbutsu(tile);
                    Add($"river.{p.Actor}", $"舍{tile}对立直家{p.Actor}为{(safe ? "现物" : "未确认现物")}。", actor: p.Actor);
                    // Keep 088's complete estimate, including qualifications. Do not parse prose as a payment.
                    if (!safe && defense.TryGetValue($"risk.estimate.{p.Actor}.{a.Id}", out var risk))
                        facts[$"endgame.risk.{p.Actor}.{a.Id}"] = risk;
                }
                if (!declare && threats.Length > 0 && threats.All(p => p.Genbutsu(tile)))
                    Add("shape", $"舍{tile}后向听数为{efficiency[a.Id].Shanten.Minimum}。");
            }
            if (ron == null) continue;
            if (a.Kind == "pass")
            {
                string duration = s.Riichi?[me] switch
                {
                    true => "立直振听至本局结束", false => "临时振听至下次自摸牌", _ => "振听持续时间未知"
                };
                Add("furiten", $"过荣后{duration}，振听限制荣和，不限制自摸。");
                Add("future", "过牌后能否再和、是否失位及最终顺位未知。", "estimate");
            }
            if (a != ron) continue;
            if (ronScore != null)
            {
                var paid = JsonNode.Parse(s.ToJson())!;
                paid["scores"] = new JsonArray([.. s.Scores.Select((v, i) => JsonValue.Create(v + ronScore.Deltas[i]))]);
                var result = Match.Resolve(State.FromJson(paid.ToJsonString()), new Outcome("win", me), Room);
                if (result.Ranking is { } places && result.Scores is { } scores)
                {
                    var route = a.Move.Target == rival ? "直击" : "非直击";
                    var boundary = result.Action switch { "end" => "终局", "repeat" => "连庄", "extend" => "延长", _ => "进局" };
                    Add("win", $"单家荣和座位{a.Move.Target}（相对座位{rival}{route}），含供托后{scores[me]}点，" +
                        $"第{ranking.IndexOf(me) + 1}→第{places.IndexOf(me) + 1}，{boundary}。");
                    continue;
                }
            }
            Add("unknown", "单家荣和结算或局界未知。", "estimate");
        }
    }
}
