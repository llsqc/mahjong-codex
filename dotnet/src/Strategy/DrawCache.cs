using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Tiles;

namespace MahjongCodex.Strategy;

public sealed record DrawAnalysis(long Version, State State, Shanten Shanten, LegalActions Legal,
    ImmutableDictionary<string, Efficiency> Ukeire, ImmutableDictionary<string, Fact> Facts);

// One instance per decision stream. Advance the version whenever rules or the event context change.
public sealed class DrawCache(IRules rules, IClock clock) : IAsyncDisposable
{
    private readonly TileMath math = new();
    private readonly object gate = new();
    private readonly Dictionary<string, (DrawAnalysis Value, ImmutableArray<Event> Events)> entries = [];
    private long current = -1;
    private bool active, closed;
    private ActionWindow? reaction;
    private CancellationToken lifetime;
    private Task<bool> worker = Task.FromResult(false);

    public Task<bool> Start(long version, State state, ImmutableArray<Event> prefix, TimeSpan deadline,
        CancellationToken token = default, IReadOnlyList<int>? reds = null, ActionWindow? reactionWindow = null)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(closed, this);
            if (version <= current) throw new ContractException("stale_version");
            current = version;
            entries.Clear();
            active = false;
            var draws = TileMath.Draws(state, reds);
            var events = Event.Prefix(prefix, state.Self);
            if (reactionWindow != null && reactionWindow.Phase is not ("discard" or "ankan" or "kakan"))
                throw new ContractException("reaction_phase");
            reaction = reactionWindow;
            lifetime = token;
            active = true;
            var previous = worker;
            worker = Task.Run(async () =>
            {
                try { await previous.ConfigureAwait(false); }
                catch (Exception) { /* Errors belong to the previous version's returned task. */ }
                bool Valid() => active && current == version && !token.IsCancellationRequested && clock.Now < deadline;
                try
                {
                    foreach (var tile in draws.Cast<Tile?>().Prepend(null))
                    {
                        if (tile == null && reactionWindow == null) continue;
                        lock (gate) if (!Valid()) return false;
                        var (next, history) = tile == null ? (state, events) : Project(state, events, tile);
                        var window = tile == null ? reactionWindow! : new ActionWindow("draw", null, null, ["riichi", "ankan", "kakan"]);
                        var legal = rules.Enumerate(next, window, history);
                        lock (gate) if (!Valid()) return false;
                        var entry = new DrawAnalysis(version, next, math.Calculate(next), legal,
                            math.ForDiscards(next, legal.Actions), Defense.Facts(next, legal.Actions, history, token));
                        lock (gate)
                        {
                            if (!Valid()) return false;
                            entries[tile?.Code ?? ""] = (entry, history);
                        }
                    }
                    lock (gate) return Valid();
                }
                catch
                {
                    Cancel(version);
                    throw;
                }
            });
            return worker;
        }
    }

    private static (State, ImmutableArray<Event>) Project(State state, ImmutableArray<Event> events, Tile tile)
    {
        var data = JsonNode.Parse(state.ToJson())!;
        data["hand"]!.AsArray().Add(tile.Code);
        data["draw"] = tile.Code;
        if (state.Remaining is int count) data["remaining"] = count - 1;
        if (!events.IsEmpty)
        {
            var last = events[^1];
            events = events.Add(Event.FromJson(JsonSerializer.Serialize(new
            {
                match_id = last.MatchId, hand_id = last.HandId, seq = checked(last.Seq + 1),
                actor = state.Self, kind = "draw", payload = new { tile = tile.Code }
            })));
        }
        return (State.FromJson(data.ToJsonString()), events);
    }

    public DrawAnalysis? Lookup(long version, State actual, ActionWindow window)
    {
        DrawAnalysis entry;
        ImmutableArray<Event> events;
        lock (gate)
        {
            if (!active || lifetime.IsCancellationRequested || version != current || !entries.TryGetValue(actual.Draw?.Code ?? "", out var cached)) return null;
            (entry, events) = cached;
            if (!JsonElement.DeepEquals(entry.State.Json, actual.Json)) return null;
            if (actual.Draw == null)
                return reaction != null && window.Phase == reaction.Phase && window.Target == reaction.Target &&
                    window.Tile == reaction.Tile && window.Buttons.SequenceEqual(reaction.Buttons) ? entry : null;
        }
        if (window.Phase != "draw") return null;
        // Hypothetical buttons do not certify a legal action. Re-enumerate the actual window.
        var legal = rules.Enumerate(actual, window, events);
        var ids = new HashSet<string>();
        foreach (var action in legal.Actions.Where(a => a.Kind is "discard" or "riichi"))
        {
            if (!entry.Legal.Actions.Any(old => old.Id == action.Id && JsonElement.DeepEquals(old.Json, action.Json))) return null;
            ids.Add(action.Id);
        }
        var answer = entry with
        {
            Legal = legal,
            Ukeire = entry.Ukeire.Where(pair => ids.Contains(pair.Key)).ToImmutableDictionary(),
            Facts = entry.Facts.Where(pair => ids.Contains(pair.Value.ActionId!)).ToImmutableDictionary()
        };
        lock (gate) return active && !lifetime.IsCancellationRequested && version == current ? answer : null;
    }

    public void Cancel(long version)
    {
        lock (gate)
        {
            if (current != version) return;
            active = false;
            entries.Clear();
        }
    }

    public async ValueTask DisposeAsync()
    {
        Task pending;
        lock (gate)
        {
            closed = true;
            active = false;
            entries.Clear();
            pending = worker;
        }
        await pending.ConfigureAwait(false);
    }
}
