using System.Collections.Immutable;
using System.Text.Json.Serialization;
using static MahjongCodex.Domain.Check;

namespace MahjongCodex.Domain;

public enum TableSourceKind { SteamVision, AkagiLog, AkagiDirect }
public enum SyncStatus { Waiting, Synchronized, Desynchronized }
public enum ReferenceSource { LocalWorker, BotReaction }
public enum AdviceSource { Offline, Akagi, Cloud }
public enum AdapterFailure { Unavailable, Unsupported, Invalid, Timeout, Cancelled }

public sealed record TableSession
{
    public TableSourceKind Source { get; }
    public long Generation { get; }

    public TableSession(TableSourceKind source, long generation)
    {
        Require(Enum.IsDefined(source) && generation > 0, "session");
        Source = source;
        Generation = generation;
    }
}

public sealed record DecisionKey([property: JsonIgnore] TableSession Session, string DecisionId);
public sealed record BoundReference(DecisionKey Key, ReferenceSource Source, Reference Value);
public sealed record Advice(DecisionKey Key, Action Action, AdviceSource Source, string Reason,
    TimeSpan Elapsed, BoundReference? Reference = null, string? AppliedStyle = null, string? FallbackReason = null);

// All local times are elapsed from the same injected origin. Never compare event ts_ms to Now.
public interface IClock { TimeSpan Now { get; } }

public sealed class MonotonicClock(TimeProvider provider) : IClock
{
    private readonly long origin = provider.GetTimestamp();
    public TimeSpan Now => provider.GetElapsedTime(origin);
}

public sealed record LegalActions(ImmutableArray<Action> Actions, bool Complete, ImmutableArray<string> Reasons);

public sealed class TableSnapshot
{
    [JsonIgnore] public TableSession Session { get; }
    public long Sequence { get; }
    public SyncStatus Sync { get; }
    public bool Live { get; }
    public State? State { get; }
    public ImmutableArray<Event> Prefix { get; }
    public bool PrefixComplete { get; }
    public DecisionKey? Key { get; }
    public LegalActions? Legal { get; }
    public TimeSpan Deadline { get; }

    public TableSnapshot(TableSession session, long sequence, SyncStatus sync, bool live,
        State? state = null, IEnumerable<Event>? prefix = null, bool prefixComplete = false,
        string? decisionId = null, LegalActions? legal = null, TimeSpan deadline = default, int? selfSeat = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        Require(sequence >= 0 && Enum.IsDefined(sync) && deadline >= TimeSpan.Zero, "snapshot");
        Session = session;
        Sequence = sequence;
        Sync = sync;
        Live = live;
        State = state;
        Require(selfSeat == null || state == null || selfSeat == state.Self, "prefix_seat");
        var events = prefix?.ToImmutableArray() ?? [];
        var seat = state?.Self ?? selfSeat;
        Require(seat.HasValue || events.IsEmpty, "prefix_seat");
        Prefix = seat.HasValue ? Event.Prefix(events, seat.Value) : events;
        PrefixComplete = prefixComplete;
        Deadline = deadline;
        Legal = legal;
        Require((decisionId == null) == (legal == null), "window");
        if (decisionId == null) return;
        Require(state != null, "window_state");
        var parts = ValidDecisionId(decisionId).Split('/');
        if (!Prefix.IsEmpty)
            Require(Prefix[0].MatchId == parts[0] && Prefix[0].HandId == parts[1], "prefix_id");
        Key = new(session, decisionId);
        Require(!legal!.Actions.IsDefault, "actions");
        foreach (var action in legal.Actions) state!.ValidateAction(action);
        Require(legal.Actions.DistinctBy(a => a.Id).Count() == legal.Actions.Length &&
            legal.Actions.DistinctBy(a => a.Move.Key).Count() == legal.Actions.Length, "action_set");
    }

    public bool IsCurrent(DecisionKey key, IClock clock, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested && Live && Sync == SyncStatus.Synchronized &&
        Key != null && Key == key && Legal is { Complete: true, Actions.Length: > 0 } &&
        !State!.Hand.Contains(null) && clock.Now < Deadline;

    public bool Accepts(BoundReference reference, IClock clock, CancellationToken cancellationToken) =>
        IsCurrent(reference.Key, clock, cancellationToken) &&
        reference.Value.DecisionId == Key!.DecisionId &&
        (Session.Source == TableSourceKind.AkagiLog
            ? reference.Source == ReferenceSource.BotReaction
            : reference.Source == ReferenceSource.LocalWorker && PrefixComplete && !Prefix.IsEmpty) &&
        reference.Value.Ranked.All(id => Legal!.Actions.Any(a => a.Id == id));
}

public interface ITableSource : IAsyncDisposable
{
    TableSession Session { get; }
    IAsyncEnumerable<TableSnapshot> ReadAsync(CancellationToken cancellationToken);
}
