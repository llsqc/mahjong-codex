using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;
using MahjongCodex.Tiles;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.GameState;

public sealed record Link(string Left, string Right);
public sealed record Estimate(int Minimum, int Maximum);
public sealed record SafeTiles(int Actor, ImmutableArray<string> Tiles);
public sealed record Strategy(string Phase, int Shanten, ImmutableArray<string> Targets,
    ImmutableArray<Link> Links, Estimate? TsumoEstimate, ImmutableArray<int> Threats,
    ImmutableArray<SafeTiles> Genbutsu, string Stance, int? FoldAtShanten);
public sealed record Summary(string DecisionId, Strategy Strategy, ImmutableArray<string> Changed);

// Only the immediately preceding same-hand summary is needed. Estimates never supply events.
internal static class StrategyMemory
{
    private static readonly TileMath MathEngine = new();

    internal static Summary Summarize(string id, State s, Summary? previous, int? declaration)
    {
        var shape = MathEngine.Calculate(s);
        var hand = s.Hand.Cast<Tile>().Distinct().OrderBy(t => t.Code, StringComparer.Ordinal);
        var counts = s.Hand.CountBy(t => t!.Base).ToDictionary();
        var rivals = Enumerable.Range(0, 4).Where(a => a != s.Self).ToArray();
        int[] threats = [.. rivals.Where(a => a == declaration || s.Riichi!.Value[a] == true)];
        var safe = rivals.Select(a => new SafeTiles(a,
            [.. hand.Where(t => s.Discards[a].Any(d => d.Tile.Base == t.Base)).Select(t => t.Code)]));
        bool locked = declaration == s.Self || s.Riichi!.Value[s.Self] == true;
        int? threshold = locked ? null : threats.Length >= 2 ? 1 : 2;
        string stance = locked ? "locked" : threats.Length == 0 ? "build" :
            shape.Minimum >= threshold ? "fold" : "caution";
        var strategy = new Strategy(Match.Phase(s), shape.Minimum, [.. Targets(s, shape, counts, locked)],
            Links(counts), shape.Minimum == 0 && s.EffectiveCount == 13 && !locked ? Points(s) : null,
            [.. threats], [.. safe], stance, threshold);
        return new(id, strategy, previous == null ? ["opening"] : Changes(previous.Strategy, strategy));
    }

    private static ImmutableArray<string> Changes(Strategy a, Strategy b)
    {
        var result = ImmutableArray.CreateBuilder<string>();
        if (a.Phase != b.Phase) result.Add("phase");
        if (a.Shanten != b.Shanten) result.Add("shanten");
        if (!a.Targets.SequenceEqual(b.Targets)) result.Add("targets");
        if (!a.Links.SequenceEqual(b.Links)) result.Add("links");
        if (a.TsumoEstimate != b.TsumoEstimate) result.Add("tsumo_estimate");
        if (!a.Threats.SequenceEqual(b.Threats)) result.Add("threats");
        if (!a.Genbutsu.Zip(b.Genbutsu).All(p => p.First.Tiles.SequenceEqual(p.Second.Tiles))) result.Add("genbutsu");
        if (a.Stance != b.Stance) result.Add("stance");
        if (a.FoldAtShanten != b.FoldAtShanten) result.Add("fold_at_shanten");
        return result.ToImmutable();
    }

    private static IEnumerable<string> Targets(State s, Shanten shape, Dictionary<string, int> counts, bool locked)
    {
        if (locked) { yield return "riichi"; yield break; }
        if (shape.Chiitoitsu == shape.Minimum) yield return "chiitoitsu";
        if (shape.Kokushi == shape.Minimum) yield return "kokushi";
        HashSet<string> honors = ["5z", "6z", "7z", $"{1 + (s.Self - s.Dealer + 4) % 4}z",
            $"{1 + "ESWN".IndexOf(s.RoundWind!, StringComparison.Ordinal)}z"];
        var groups = s.Melds[s.Self];
        if (honors.Any(t => counts.GetValueOrDefault(t) >= 2) || groups.Any(g => honors.Contains(g.Consumed[0].Base)))
            yield return "yakuhai";
        if (groups.Any(g => g.Kind != "ankan")) yield break;
        if (counts.Keys.Concat(groups.Select(g => g.Consumed[0].Base)).All(t => t[1] != 'z' && t[0] is not ('1' or '9')))
            yield return "tanyao";
        yield return "menzen_tsumo";
    }

    private static ImmutableArray<Link> Links(Dictionary<string, int> counts)
    {
        List<(int Rank, string A, string B)> options = [];
        foreach (var (t, n) in counts)
        {
            if (n >= 2) options.Add((1, t, t));
            if (t[1] == 'z') continue;
            string At(int step) => $"{t[0] - '0' + step}{t[1]}";
            for (int step = 1; step <= 2; step++)
            {
                var other = At(step);
                if (!counts.ContainsKey(other)) continue;
                bool wide = step == 1 && t[0] != '1' && other[0] != '9';
                bool covered = step == 1 ? counts.ContainsKey(At(-1)) || counts.ContainsKey(At(2)) :
                    counts.ContainsKey(At(1));
                options.Add((covered ? 3 : wide ? 0 : 2, t, other));
            }
        }
        return [.. options.OrderBy(x => x.Rank).ThenBy(x => x.A, StringComparer.Ordinal)
            .ThenBy(x => x.B, StringComparer.Ordinal).Take(3).Select(x => new Link(x.A, x.B))];
    }

    private static Estimate? Points(State s)
    {
        var visible = TileMath.VisibleCounts(s);
        List<int> values = [];
        for (int i = 0; i < 34; i++)
        {
            string tile = $"{1 + i % 9}{"mpsz"[i / 9]}";
            if (visible.GetValueOrDefault(tile) >= 4) continue;
            var data = JsonNode.Parse(s.ToJson())!;
            data["hand"]!.AsArray().Add(tile);
            data["draw"] = tile;
            var win = Action.FromJson(JsonSerializer.Serialize(new { id = "estimate", kind = "tsumo", target = s.Self, tile }));
            var score = Rules.Settle(State.FromJson(data.ToJsonString()), win, new());
            if (score != null) values.Add(score.Score.Deltas[s.Self]);
        }
        return values.Count == 0 ? null : new(values.Min(), values.Max());
    }
}
