using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Tiles;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Strategy;

public sealed record Supply(string Base, int Unseen, ImmutableArray<(string Code, int? Count)> Codes)
{
    internal Supply Consume(string draw) => new(Base, Unseen - 1,
        [.. Codes.Select(c => c.Code == draw ? (c.Code, Count: c.Count - 1) : c).Where(c => c.Count != 0)]);
}

public sealed record Shape(string Discard, int Shanten, ImmutableArray<Supply> Improvements)
{
    public int Unseen => Improvements.Sum(t => t.Unseen);
    public ImmutableArray<string> Waits => Shanten == 0 ? [.. Improvements.Select(t => t.Base)] : [];
    internal static IOrderedEnumerable<T> Order<T>(IEnumerable<T> items, Func<T, Shape> shape) =>
        items.OrderBy(x => shape(x).Shanten).ThenByDescending(x => shape(x).Unseen)
            .ThenByDescending(x => shape(x).Improvements.Length)
            .ThenBy(x => shape(x).Discard, StringComparer.Ordinal);
}

public sealed record Branch(string Draw, int AfterDraw, ImmutableArray<Shape> Choices);
public sealed record Projection(string ActionId, Shape Current, ImmutableArray<Branch> Branches);
public sealed record SearchResult(string Status, int Probes, int Horizon, ImmutableArray<Projection> Projections,
    bool CacheHit = false);

public sealed class Lookahead(IClock clock, TileMath math)
{
    private static ImmutableArray<Supply> Inventory(State state, IReadOnlyList<int>? reds)
    {
        if (reds != null && (reds.Count != 3 || reds.Any(n => n is < 0 or > 4)))
            throw new ContractException("red_quota");
        var counts = TileMath.VisibleCounts(state);
        var redCounts = state.Hand.Concat(state.DoraIndicators).OfType<Tile>()
            .Concat(state.Discards.SelectMany(row => row).Where(d => d.CalledBy == null).Select(d => d.Tile))
            .Concat(state.Melds.SelectMany(row => row).SelectMany(m => m.Consumed.Append(m.Tile)).OfType<Tile>())
            .Where(t => t.Code[0] == '0').CountBy(t => t.Code).ToDictionary();
        var pool = ImmutableArray.CreateBuilder<Supply>();
        for (int i = 0; i < 34; i++)
        {
            string code = $"{i % 9 + 1}{"mpsz"[i / 9]}";
            int left = 4 - counts[code];
            ImmutableArray<(string, int?)> codes = [(code, left)];
            if (i < 27 && i % 9 == 4)
            {
                string red = "0" + code[1];
                if (reds == null) codes = [(code, null), (red, null)];
                else
                {
                    int redLeft = reds[i / 9] - redCounts.GetValueOrDefault(red);
                    if (redLeft < 0 || redLeft > left) throw new ContractException("red_quota_conflict");
                    codes = redLeft == 0 ? [(code, left)] : redLeft == left ? [(red, left)] :
                        [(code, left - redLeft), (red, redLeft)];
                }
            }
            if (left > 0) pool.Add(new(code, left, codes));
        }
        return pool.ToImmutable();
    }

    private sealed class Stop(string status) : Exception(status);

    public SearchResult Evaluate(State state, IEnumerable<Action> actions, int maxProbes, TimeSpan deadline,
        CancellationToken token = default, IReadOnlyList<int>? reds = null, System.Action<SearchResult>? progress = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxProbes);
        int horizon = Math.Min(2, (state.Remaining ?? 8) / 4);
        int probes = 0;
        var done = ImmutableArray.CreateBuilder<Projection>();
        var memo = new Dictionary<string, int>();
        // The count-only ITileMath overload loses the four-copy constraint on fixed melds.
        JsonNode? snapshot = state.Melds[state.Self].IsEmpty ? null : JsonNode.Parse(state.ToJson());
        if (snapshot != null) snapshot["draw"] = null;

        void Check()
        {
            if (token.IsCancellationRequested) throw new Stop("cancelled");
            if (clock.Now >= deadline) throw new Stop("timeout");
        }

        int Distance(ImmutableArray<Tile> hand)
        {
            Check();
            if (probes >= maxProbes) throw new Stop("budget");
            probes++; // Even memoized queries consume the same fixed budget.
            string key = string.Concat(hand.Select(t => t.Base).Order(StringComparer.Ordinal));
            if (memo.TryGetValue(key, out int value)) return value;
            if (snapshot == null) value = math.Calculate(hand, 0).Minimum;
            else
            {
                snapshot["hand"] = JsonSerializer.SerializeToNode(hand.Select(t => t.Code));
                value = math.Calculate(State.FromJson(snapshot.ToJsonString())).Minimum;
            }
            if (memo.Count < 32768) memo.Add(key, value);
            return value;
        }

        Shape EvaluateShape(ImmutableArray<Tile> kept, Tile discard, ImmutableArray<Supply> pool)
        {
            int before = Distance(kept);
            return new(discard.Code, before, [.. pool.Where(t => Distance(kept.Add(new(t.Base))) < before)]);
        }

        IEnumerable<Branch> Expand(ImmutableArray<Tile> kept, ImmutableArray<Supply> pool, bool locked)
        {
            foreach (var item in pool)
            foreach (var (code, _) in item.Codes)
            {
                var draw = new Tile(code);
                var next = kept.Add(draw);
                int after = Distance(next);
                ImmutableArray<Shape> choices = [];
                if (after >= 0 && horizon == 2)
                {
                    var rest = item.Unseen == 1 ? pool.Remove(item) : pool.Replace(item, item.Consume(code));
                    IEnumerable<Tile> options = locked ? [draw] : next.Distinct().OrderBy(t => t.Code, StringComparer.Ordinal);
                    choices = [.. Shape.Order(options.Select(t => EvaluateShape(next.Remove(t), t, rest)), s => s)];
                }
                yield return new(code, after, choices);
            }
        }

        SearchResult Result(string status) => new(status, probes, horizon, done.ToImmutable());
        try
        {
            Check();
            if (maxProbes == 0) return Result("budget");
            if (state.Hand.Contains(null)) throw new ContractException("unknown_hand");
            var pool = Inventory(state, reds);
            var hand = state.Hand.OfType<Tile>().ToImmutableArray();
            var ids = new HashSet<string>();
            foreach (var action in actions)
            {
                Check();
                if (!ids.Add(action.Id)) throw new ContractException("duplicate_action_id");
                if (action.Kind is not ("discard" or "riichi")) continue;
                state.ValidateAction(action);
                var discard = action.Move.Tile!;
                var kept = hand.Remove(discard);
                var current = EvaluateShape(kept, discard, pool);
                bool locked = action.Kind == "riichi" || state.Riichi?[state.Self] == true;
                ImmutableArray<Branch> branches = horizon == 0 ? [] : [.. Expand(kept, pool, locked)];
                Check();
                done.Add(new(action.Id, current, branches));
                progress?.Invoke(Result("running"));
            }
            Check();
            return Result("complete");
        }
        catch (Stop stop) { return Result(stop.Message); }
    }
}
