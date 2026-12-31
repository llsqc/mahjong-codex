using System.Collections.Immutable;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Tiles;

namespace MahjongCodex.Strategy;

public sealed class Search : ISearch
{
    private readonly IClock clock;
    private readonly Lookahead engine;
    private readonly int budget;
    private readonly int capacity;
    private readonly ImmutableArray<int>? reds;
    private readonly LinkedList<(CacheKey Key, SearchResult Value)> cache = new();
    private sealed record CacheKey(TableSession Session, string Hand, string State, string Actions);

    public Search(IClock clock, int maxProbes = 500000, int capacity = 4, IReadOnlyList<int>? reds = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxProbes);
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        this.clock = clock;
        budget = maxProbes;
        this.capacity = capacity;
        this.reds = reds?.ToImmutableArray();
        engine = new(clock, new TileMath());
    }

    private static TimeSpan Limit(TableSnapshot turn, TimeSpan deadline) =>
        deadline < turn.Deadline ? deadline : turn.Deadline;

    public SearchResult Analyze(TableSnapshot turn, TimeSpan deadline, CancellationToken token = default,
        System.Action<SearchResult>? progress = null)
    {
        deadline = Limit(turn, deadline);
        int horizon = Math.Min(2, (turn.State?.Remaining ?? 8) / 4);
        SearchResult Empty(string status) => new(status, 0, horizon, []);
        if (token.IsCancellationRequested) return Empty("cancelled");
        if (clock.Now >= deadline) return Empty("timeout");
        if (turn.Key == null || !turn.Live || turn.Sync != SyncStatus.Synchronized ||
            turn.Legal is not { Complete: true, Actions.Length: > 0 } || turn.State!.Hand.Contains(null))
            return Empty("invalid");
        var actions = turn.Legal.Actions;
        string id = turn.Key.DecisionId;
        var key = new CacheKey(turn.Session, id[..id.LastIndexOf('/')], turn.State.ToJson(),
            JsonSerializer.Serialize(actions.Select(a => a.ToJson()).Order(StringComparer.Ordinal)));
        SearchResult? hit = null;
        lock (cache)
        {
            for (var node = cache.First; node != null; node = node.Next)
            {
                if (node.Value.Key != key) continue;
                hit = node.Value.Value;
                cache.Remove(node);
                cache.AddFirst(node);
                break;
            }
        }
        SearchResult result;
        if (hit != null)
        {
            var byId = hit.Projections.ToDictionary(p => p.ActionId);
            result = hit with { CacheHit = true, Probes = 0,
                Projections = [.. actions.Where(a => byId.ContainsKey(a.Id)).Select(a => byId[a.Id])] };
        }
        else result = engine.Evaluate(turn.State, actions, budget, deadline, token, reds, progress);
        if (result.Status != "complete") return result;
        if (token.IsCancellationRequested) return Empty("cancelled");
        if (clock.Now >= deadline) return Empty("timeout");
        if (capacity > 0 && hit == null)
        {
            lock (cache)
            {
                if (cache.First is { Value.Key: var old } && (old.Session != key.Session || old.Hand != key.Hand))
                    cache.Clear();
                cache.AddFirst((key, result));
                if (cache.Count > capacity) cache.RemoveLast();
            }
        }
        return result;
    }

    public ImmutableArray<Candidate> Rank(TableSnapshot turn, TimeSpan deadline, CancellationToken cancellationToken)
    {
        var result = Analyze(turn, deadline, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (result.Status != "complete") return [];
        var state = turn.State!;
        var actions = turn.Legal!.Actions;
        var facts = Defense.Facts(state, actions, turn.PrefixComplete ? turn.Prefix : [], cancellationToken);
        var ordered = Shape.Order(result.Projections, p => p.Current).GetEnumerator();
        using (ordered)
        {
            var candidates = ImmutableArray.CreateBuilder<Candidate>();
            foreach (var action in actions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (clock.Now >= Limit(turn, deadline)) return [];
                // Non-discards keep their slots. Structural search has no win/call utility function.
                if (action.Kind is not ("discard" or "riichi"))
                {
                    candidates.Add(new(action, ImmutableDictionary<string, Fact>.Empty));
                    continue;
                }
                ordered.MoveNext();
                var projection = ordered.Current;
                var shape = projection.Current;
                var id = projection.ActionId;
                var own = facts.Where(pair => pair.Value.ActionId == id).ToImmutableDictionary()
                    .Add("ukeire." + id, Defense.Make(state.Self, id,
                        $"舍牌后向听数为{shape.Shanten}，改善牌中未见{shape.Unseen}张（含他家暗手等）。"));
                candidates.Add(new(actions.Single(a => a.Id == id), own));
            }
            cancellationToken.ThrowIfCancellationRequested();
            return clock.Now < Limit(turn, deadline) ? candidates.ToImmutable() : [];
        }
    }
}
