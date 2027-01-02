using MahjongCodex.Decision;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.WebMatch;
using MahjongCodex.WebStream;

namespace MahjongCodex.WebFlow;

/// <summary>Single consumer. Poll and dispose serially. The caller owns the session's client.</summary>
public sealed class Flow : IAsyncDisposable
{
    private readonly Tail tail;
    private readonly Guard guard = new();
    private readonly Matcher matcher = new();
    private readonly IClock clock;
    private readonly Func<Scheduler> createScheduler;
    private Scheduler? scheduler;
    private readonly string format;
    private Tracker? tracker;
    private readonly bool budgeted;
    private ResponseBudget? budget;
    public bool Unconfirmed => budget != null && reference == null;
    public ResponseBudget? Budget => budget;

    private Opportunity? opportunity;
    private BoundReference? reference;
    private Task<(Advice? Advice, bool Failed)>? pending;
    private TimeSpan last;
    private int match;
    private bool submitted, closed;

    public TableSession Session { get; }
    public TableSnapshot? Snapshot { get; private set; }
    public SyncStatus Sync { get; private set; } = SyncStatus.Waiting;
    public bool IsPending => pending != null;
    public DecisionKey? ActiveKey => opportunity != null && Snapshot?.Key is { } key &&
        clock.Now >= last && Snapshot.IsCurrent(key, clock, default) &&
        (budget == null || budget.CanPresent(key, clock, default)) ? key : null;

    public Flow(string path, TableSession session, string matchFormat, IClock clock,
        TimeProvider timers, ICodexClient client, Func<Exception, AdapterFailure>? classify = null)
        : this(null, path, session, matchFormat, clock, timers, client, classify) { }

    public Flow(Tail reader, TableSession session, string matchFormat, IClock clock,
        TimeProvider timers, ICodexClient client, Func<Exception, AdapterFailure>? classify = null)
        : this(reader ?? throw new ArgumentNullException(nameof(reader)), null, session, matchFormat,
            clock, timers, client, classify) { }

    private Flow(Tail? reader, string? path, TableSession session, string matchFormat, IClock clock,
        TimeProvider timers, ICodexClient client, Func<Exception, AdapterFailure>? classify)
    {
        if (session.Source != TableSourceKind.AkagiLog || matchFormat is not ("east_only" or "hanchan"))
            throw new ArgumentException("web_session");
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(timers);
        Session = session;
        format = matchFormat;
        this.clock = clock;
        createScheduler = () => new(session, clock, timers, client, classify: classify);
        budgeted = reader != null;
        tail = reader ?? new(path!);
    }

    private TimeSpan Now()
    {
        var now = clock.Now;
        if (now < last) throw new ContractException("clock");
        return last = now;
    }

    private void Revoke()
    {
        budget = null;
        opportunity = null;
        reference = null;
        submitted = false;
        pending = null;
        scheduler?.Cancel();
    }

    private void Retire(SyncStatus status)
    {
        Revoke();
        matcher.Reset();
        scheduler?.Dispose();
        scheduler = null;
        tracker = null;
        Snapshot = null;
        Sync = status;
    }

    private void Fail()
    {
        guard.Desync();
        Retire(SyncStatus.Desynchronized);
    }

    private void Feed(WebRow input)
    {
        var gate = guard.Feed(input, Now());
        if (gate.Operation == GuardOperation.Drop) return;
        if (gate.Operation == GuardOperation.Reset)
        {
            Retire(SyncStatus.Desynchronized);
            return;
        }

        var row = input with { Live = input.Live && gate.Allow };
        if (row.Kind == RowKind.MjaiEvent)
        {
            // Feed the event before clearing any early reaction held by Matcher.
            Revoke();
            var type = row.Data.GetProperty("event").GetProperty("type").GetString();
            if (type == "start_game")
            {
                scheduler = createScheduler();
                tracker = new(Session, $"web-{++match}", format);
            }
            var turn = Snapshot = tracker!.Feed(row);
            Sync = turn.Sync;
            if (type == "end_game")
            {
                Retire(SyncStatus.Waiting);
                return;
            }
            if (turn.Key is { } key && turn.IsCurrent(key, clock, default) &&
                turn.Legal!.Actions.Length >= 2 && tracker.Context is { } context)
            {
                opportunity = new(context.Window, row.Seen, turn.Deadline, Context: context);
                if (budgeted) budget = new(turn, opportunity);
            }
        }

        var now = Now();
        // Reserve the final 1.5 seconds for fallback and presentation, as in web/flow.
        var window = opportunity != null &&
            now < (budget?.Cutoff ?? Snapshot!.Deadline - TimeSpan.FromMilliseconds(1500)) ? Snapshot : null;
        var bound = matcher.Feed(row, window, now);
        if (row.Kind == RowKind.BotReaction && (!row.Live || opportunity != null && window == null))
            matcher.Cancel();
        else if (bound != null && window != null && window.Accepts(bound, clock, default))
            reference ??= bound;
    }

    // Observe exceptions even if a later event detaches this task before the next poll.
    private async Task<(Advice?, bool)> DecideAsync(TableSnapshot turn, BoundReference? bound,
        Opportunity start, CancellationToken token)
    {
        try
        {
            if (budget != null)
            {
                var result = await scheduler!.DecideBudgetedAsync(budget, bound == null ? [] : [bound], token)
                    .ConfigureAwait(false);
                return (result.Advice, false);
            }
            return (await scheduler!.DecideAsync(turn, bound!, start).ConfigureAwait(false), false);
        }
        catch (Exception) { return (null, true); }
    }

    /// <summary>Drain input first. Returns only newly displayable advice, never waits for a reply.</summary>
    public async ValueTask<Advice?> PollAsync(CancellationToken cancellationToken = default)
    {
        if (closed) return null;
        try
        {
            foreach (var row in await tail.PollAsync(Now(), cancellationToken).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try { Feed(row); }
                catch (ContractException) { Fail(); }
            }
            cancellationToken.ThrowIfCancellationRequested();
            Now();
            if (opportunity == null) return null;
            if (ActiveKey == null)
            {
                Revoke();
                matcher.Cancel();
                return null;
            }
            if (!submitted && (reference != null || budget?.Remaining(clock) == TimeSpan.Zero))
            {
                submitted = true;
                pending = DecideAsync(Snapshot!, reference, opportunity, cancellationToken);
            }
            if (pending is not { IsCompleted: true } done) return null;
            pending = null;
            var (advice, failed) = await done.ConfigureAwait(false);
            if (failed)
            {
                Fail();
                return null;
            }
            cancellationToken.ThrowIfCancellationRequested();
            return advice != null && advice.Key == ActiveKey && advice.Reference == reference &&
                Snapshot!.Accepts(reference!, clock, cancellationToken) ? advice : null;
        }
        catch (OperationCanceledException) { Fail(); throw; }
        catch (Exception ex) when (ex is ContractException or IOException or UnauthorizedAccessException)
        {
            Fail();
            return null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (closed) return;
        closed = true;
        Retire(SyncStatus.Waiting);
        guard.Reset();
        await tail.DisposeAsync().ConfigureAwait(false);
    }
}
