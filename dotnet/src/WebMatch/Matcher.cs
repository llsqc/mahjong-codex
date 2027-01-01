using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebMatch;

/// <summary>Single ordered stream. Retain the trigger's immutable snapshot until the next event.</summary>
public sealed class Matcher : IMatcher
{
    private sealed record Window(Trigger Trigger, TableSnapshot Turn, long Stamp, bool Repeated);
    private sealed record Pending(TimeSpan Seen, Trigger? Signature, long Stamp, Window? Prior);
    private sealed record Pair(Event TriggerEvent, long Through);
    private sealed record Clock(TimeSpan Now) : IClock;

    private static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);
    private readonly Dictionary<(Trigger, int), Pending> early = [];
    private readonly HashSet<Trigger> seen = [];
    private readonly HashSet<DecisionKey> ids = [];
    private readonly Dictionary<Trigger, Pair> answered = [];
    private TableSession? session;
    private Window? active;
    private WebRow? replacement, waitingReply;
    private bool ambiguousReply;
    private Window? resolved;
    // A diagnostic never participates in Resolve or authorizes a reply.
    private Window? repeatedDraw;
    private readonly Dictionary<(Trigger, int), (TimeSpan Seen, long Stamp)> blocked = [];
    // Unbounded decision windows are opt-in for the authorized practice reader only.
    public bool UntilAction { get; init; }
    private bool ActionBound(TableSnapshot turn) => UntilAction && turn.Deadline == TimeSpan.MaxValue;
    public bool RepeatedEarly { get; private set; }
    private long epoch, sequence;
    private TimeSpan last;

    public void Cancel()
    {
        active = resolved = repeatedDraw = null;
        RepeatedEarly = false;
        replacement = waitingReply = null;
        ambiguousReply = false;
        early.Clear();
        blocked.Clear();
    }

    private void ClearHand()
    {
        Cancel();
        seen.Clear();
        ids.Clear();
        answered.Clear();
    }

    public void Reset()
    {
        ClearHand();
        session = null;
        epoch = sequence = 0;
        last = default;
    }

    public BoundReference? Feed(WebRow row, TableSnapshot? turn, TimeSpan now)
    {
        RepeatedEarly = false;
        if (row.Epoch < epoch) return null;
        if (row.Epoch > epoch)
        {
            Reset();
            epoch = row.Epoch;
        }
        if (epoch == 0 || row.Seq <= sequence || row.Seen < TimeSpan.Zero || now < row.Seen || now < last)
        {
            Cancel();
            return null;
        }
        if (row.Seq != sequence + 1) Cancel();
        sequence = row.Seq;
        last = now;
        if (row.Kind == RowKind.Reset)
        {
            ClearHand();
            session = null;
            return null;
        }
        try
        {
            var observed = turn;
            if (turn != null)
            {
                if (turn.Session.Source != TableSourceKind.AkagiLog ||
                    session != null && session != turn.Session) throw new FormatException();
                if (row.Kind == RowKind.MjaiEvent) session = turn.Session;
                if (turn.Key == null) turn = null;
            }
            foreach (var item in early)
                if (now - item.Value.Seen >= Wait) early.Remove(item.Key);
            var data = row.Data;
            long stamp = data.GetProperty("ts_ms").GetInt64();
            if (stamp < 0) throw new FormatException();
            if (row.Kind == RowKind.MjaiEvent && data.GetProperty("kind").GetString() == "mjai_event")
            {
                active = resolved = repeatedDraw = null;
                var draw = replacement;
                var buffered = waitingReply;
                bool conflict = ambiguousReply;
                replacement = waitingReply = null;
                ambiguousReply = false;
                var kind = data.GetProperty("event").GetProperty("type").GetString();
                try
                {
                    if (kind == "tsumo" && row.Live && observed is { Key:null, State.Draw:not null, Prefix.Length:>=2 }
                        && observed.Prefix[^2].Kind is "daiminkan" or "ankan" or "kakan"
                        && observed.Prefix[^1].Actor == observed.State.Self)
                    {
                        replacement = row;
                        return null;
                    }
                    if (kind == "dora" && draw is { } d && turn != null)
                    {
                        if (conflict || !row.Live || !ActionBound(turn) &&
                            (last - d.Seen >= Limit || turn.Deadline != d.Seen + Limit) || stamp < d.Data.GetProperty("ts_ms").GetInt64())
                            return null;
                        // Open only on the tracker's complete snapshot. Reuse the draw coordinates,
                        // never a fresh five-second budget or a different decision.
                        var drawStamp = d.Data.GetProperty("ts_ms").GetInt64();
                        Open(row,turn,drawStamp,d.Data.GetProperty("event"));
                        if (active == null || buffered is not { } reply) return null;
                        long responseStamp = reply.Data.GetProperty("ts_ms").GetInt64();
                        if (responseStamp < drawStamp) { active = null; return null; }
                        return Reply(reply,turn,responseStamp);
                    }
                    return Open(row, turn, stamp);
                }
                finally { early.Clear(); blocked.Clear(); }
            }
            if (row.Kind != RowKind.BotReaction || data.GetProperty("kind").GetString() != "bot_reaction")
                throw new FormatException();
            if (replacement != null)
            {
                if (waitingReply.HasValue || !row.Live) ambiguousReply = true;
                else waitingReply = row;
                return null;
            }
            if (row.Live && now - row.Seen < Limit) return Reply(row, turn, stamp);
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or KeyNotFoundException
            or JsonException or OverflowException or ArgumentException)
        {
            Cancel();
        }
        return null;
    }

    private BoundReference? Open(WebRow row, TableSnapshot? turn, long stamp, JsonElement? trigger = null)
    {
        var raw = trigger ?? row.Data.GetProperty("event");
        string? type = raw.GetProperty("type").GetString();
        if (type is "start_game" or "start_kyoku" or "end_game" or "end_kyoku")
        {
            ClearHand();
            return null;
        }
        if (type is not ("tsumo" or "dahai" or "chi" or "pon" or "ankan" or "kakan") ||
            type == "tsumo" && raw.GetProperty("pai").GetString() == "?") return null;

        var key = Trigger.Parse(raw);
        bool repeated = !seen.Add(key);
        if (!row.Live || turn?.Key == null || turn.Sequence != row.Seq ||
            !turn.IsCurrent(turn.Key, new Clock(last), default) || !ActionBound(turn) && turn.Deadline - row.Seen > Limit ||
            !turn.PrefixComplete || turn.Prefix.IsEmpty || !turn.Legal!.Reasons.IsDefaultOrEmpty ||
            Trigger.From(turn.Prefix[^1]) != key || !ids.Add(turn.Key)) return null;

        int self = turn.State!.Self;
        if (key.Actor == self)
        {
            if (key.Kind is not ("draw" or "chi" or "pon")) return null;
            if (key.Kind == "draw" && key.Tile != turn.State.Draw?.Code) return null;
        }
        else if (key.Kind is not ("discard" or "ankan" or "kakan")) return null;

        var before = turn.Prefix.Take(turn.Prefix.Length - 1);
        var previous = before.LastOrDefault(e => Trigger.From(e) == key);
        var window = new Window(key, turn, stamp, previous != null);
        if (window.Repeated && key.Kind == "draw")
        {
            repeatedDraw = window;
            RepeatedEarly = early.TryGetValue((key, self), out var buffered) && buffered.Stamp < stamp ||
                blocked.TryGetValue((key, self), out var refused) && last - refused.Seen < Wait && refused.Stamp < stamp;
        }
        if (repeated || previous != null)
        {
            // The immediately preceding identical trigger must have been resolved,
            // with a distinct intervening action by that same player.
            if (key.Kind is not ("draw" or "discard") || previous == null || !answered.Remove(key, out var pair) ||
                previous.MatchId != pair.TriggerEvent.MatchId || previous.HandId != pair.TriggerEvent.HandId ||
                previous.Seq != pair.TriggerEvent.Seq || previous.Kind != pair.TriggerEvent.Kind || stamp <= pair.Through ||
                !before.Any(e => e.Seq > previous.Seq && e.Actor == key.Actor &&
                    (key.Kind == "draw" ? e.Kind == "discard" : e.Kind is "draw" or "chi" or "pon"))) return null;
        }

        if (early.TryGetValue((key, self), out var pending) && (!window.Repeated || pending.Stamp >= stamp))
        {
            if (pending.Prior is { } prior && (stamp <= prior.Stamp ||
                turn.Prefix.Length != prior.Turn.Prefix.Length + 1 ||
                !before.Select(e => e.ToJson()).SequenceEqual(prior.Turn.Prefix.Select(e => e.ToJson()))))
                return null;
            return pending.Signature == null ? null : Resolve(window, pending.Signature, pending.Stamp);
        }
        active = window;
        return null;
    }

    private BoundReference? Reply(WebRow row, TableSnapshot? turn, long stamp)
    {
        var data = row.Data;
        var key = Trigger.Parse(data.GetProperty("trigger"));
        int seat = Trigger.Seat(data.GetProperty("actor_id"));
        Trigger Signature() => Trigger.Parse(data.GetProperty("action"), seat);
        if (turn == null) active = null;
        if (repeatedDraw is { } draw && turn == draw.Turn && last < draw.Turn.Deadline &&
            key == draw.Trigger && seat == draw.Turn.State!.Self && stamp < draw.Stamp)
            RepeatedEarly = true;
        if (active is { } window)
        {
            if (turn != window.Turn || last >= window.Turn.Deadline) throw new FormatException();
            if (key == window.Trigger && seat == turn.State!.Self)
            {
                if (window.Repeated && stamp < window.Stamp) return null;
                active = null;
                return Resolve(window, Signature(), stamp);
            }
        }
        else if (turn != null)
        {
            // Only a distinct, immediately following trigger may use an early reply
            // while the caller still holds the previous, already answered snapshot.
            if (resolved is not { } previous || turn != previous.Turn || seat != turn.State!.Self ||
                previous.Trigger.Kind != "discard" || last >= turn.Deadline || stamp <= previous.Stamp ||
                key.Actor != seat || !(key.Kind == "draw" && (previous.Trigger.Actor + 1) % 4 == seat ||
                key.Kind is "chi" or "pon" && key.Target == previous.Trigger.Actor && key.Tile == previous.Trigger.Tile))
                return null;
        }

        if (last - row.Seen >= Wait) return null;
        if (seen.Contains(key) && !answered.ContainsKey(key))
        {
            // An unresolved preceding draw must still block matching. Keep only timing
            // until the next event, separately from the actionable early buffer.
            if (key.Kind == "draw")
            {
                if (blocked.TryGetValue((key, seat), out var old) && last - old.Seen < Wait)
                    blocked[(key, seat)] = (old.Seen, Math.Min(stamp, old.Stamp));
                else if (blocked.Count < 32) blocked[(key, seat)] = (row.Seen, stamp);
            }
            return null;
        }
        var signature = Signature();
        if (early.TryGetValue((key, seat), out var prior))
            early[(key, seat)] = prior with { Signature = prior.Signature == signature ? signature : null,
                Stamp = Math.Min(prior.Stamp, stamp) };
        else if (early.Count < 32) early.Add((key, seat), new(row.Seen, signature, stamp, resolved));
        else Cancel();
        return null;
    }

    // Called only after Feed has validated the actual trigger, not as a substitute for it.
    public BoundReference? RecoverEarly(WebRow reply, WebRow trigger, TableSnapshot? turn)
    {
        if (active is not { Repeated:false } window || turn != window.Turn ||
            !trigger.Live || trigger.Kind != RowKind.MjaiEvent || trigger.Seq != sequence ||
            trigger.Epoch != epoch || reply.Epoch != epoch || !reply.Live ||
            reply.Kind != RowKind.BotReaction || reply.Seen > trigger.Seen ||
            last - reply.Seen > TimeSpan.FromMilliseconds(150) || last >= turn.Deadline)
            return null;
        long stamp = reply.Data.GetProperty("ts_ms").GetInt64();
        if (stamp < 0 || window.Stamp - stamp is < 0 or > 20 ||
            window.Stamp != trigger.Data.GetProperty("ts_ms").GetInt64() ||
            !JsonElement.DeepEquals(reply.Data.GetProperty("trigger"),trigger.Data.GetProperty("event")) ||
            Trigger.Seat(reply.Data.GetProperty("actor_id")) != turn.State!.Self ||
            Trigger.Parse(reply.Data.GetProperty("trigger")) != window.Trigger) return null;
        var result = Resolve(window,Trigger.Parse(reply.Data.GetProperty("action"),turn.State.Self),stamp);
        if (result != null) active = null;
        return result;
    }

    private BoundReference? Resolve(Window window, Trigger signature, long stamp)
    {
        var turn = window.Turn;
        var candidates = turn.Legal!.Actions.Where(a => signature.Matches(window.Trigger, a.Move))
            .Take(2).ToArray();
        if (candidates.Length != 1) return null;
        var action = candidates[0];
        var value = Reference.FromJson(JsonSerializer.Serialize(new
        {
            decision_id = turn.Key!.DecisionId, action_id = action.Id, ranked = new[] { action.Id }
        }));
        var result = new BoundReference(turn.Key, ReferenceSource.BotReaction, value);
        if (!turn.Accepts(result, new Clock(last), default)) return null;
        if (window.Trigger.Kind is "draw" or "discard")
        {
            long through = Math.Max(window.Stamp, stamp);
            answered[window.Trigger] = new(turn.Prefix[^1], through);
            if (window.Trigger.Kind == "discard") resolved = window with { Stamp = through };
        }
        return result;
    }
}
