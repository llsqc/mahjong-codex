using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.WebStream;
using MahjongCodex.Akagi;
using MahjongCodex.Codex;
using MahjongCodex.Decision;
using MahjongCodex.Desktop;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Replay;
using MahjongCodex.Vision;
using MahjongCodex.WebFlow;

namespace MahjongCodex.App;

/// <summary>Explicit synthetic targets only. Invoke on the model's dispatcher.
/// Poll serially. New observations, frame loss and switching may interrupt decisions.</summary>
public sealed class OfflineHost(ShellViewModel model, IClock clock, TimeProvider timers,
    Func<ISimulatedTransport> connect) : IAsyncDisposable
{
    private readonly SemaphoreSlim transitions = new(1);
    private Binding? current;
    private long generation;
    private bool closed, failed;
    public string? Error { get; private set; }
    public TableSession? Session => current?.Session;
    public bool Pending => current?.Web?.IsPending == true;
    public DecisionKey? ActiveKey => current?.Web?.ActiveKey ??
        (current is { Observation: { } turn, Context.Key: { } key } b &&
         turn.IsCurrent(key, clock, b.Stop.Token) ? key : null);
    public TableSnapshot? Snapshot => current?.Web?.Snapshot ?? current?.Observation;

    private UI.DesktopSession? display;

    public UI.DesktopSession AttachDisplay(string settingsFile)
        => AttachDisplay(settingsFile, () => Session is { } session ? StopAsync(session) : Task.CompletedTask);

    internal UI.DesktopSession AttachDisplay(string settingsFile, Func<Task> stop)
    {
        if (closed || current != null || display != null) throw new InvalidOperationException();
        return display = new(model, clock, settingsFile, stop);
    }

    private IAdviceView? Begin(TableSnapshot view, TimeSpan seen, CancellationToken token) =>
        display == null ? model.Begin(view, token) : display.Begin(view, seen, token,
            () => Session == view.Session && ActiveKey == view.Key && Snapshot?.State == view.State);

    private void Deliver(IAdviceView? port, Advice result)
    {
        if (display == null) port?.Show(result);
        else display.Deliver(port, result);
    }

    public Task BindLogAsync(string syntheticPath, string format) =>
        SwitchAsync(TableSourceKind.AkagiLog, format, b =>
            b.Web = new Flow(syntheticPath, b.Session, format, clock, timers, b.Client, Classify));

    internal Task BindSelectedAsync(Tail reader, string format, bool warmup, CancellationToken token) =>
        SwitchAsync(TableSourceKind.AkagiLog, format, b =>
        {
            token.ThrowIfCancellationRequested();
            b.Web = new Flow(reader, b.Session, format, clock, timers, b.Client, Classify);
            if (warmup) b.Client.Warm(clock.Now + TimeSpan.FromSeconds(1), token);
        });

    internal bool Unconfirmed => current?.Unconfirmed == true;

    public Task BindVisionAsync(WindowId target, string format,
        Func<LatestFrameSource, IDisposable> subscribe,
        Func<Func<TableSnapshot, ReplayContext?>, ILocalWorker> fakeWorker,
        SteamRegions? regions = null) =>
        SwitchAsync(TableSourceKind.SteamVision, format, b =>
        {
            b.Regions = regions;
            b.Frames = new(target, clock);
            b.Subscription = subscribe(b.Frames) ?? throw new InvalidOperationException();
            b.Worker = fakeWorker(b.ReplayFor) ?? throw new InvalidOperationException();
            b.Decisions = new(b.Session, clock, timers, b.Client, b.Worker, classify: Classify);
        });

    private static AdapterFailure Classify(Exception ex) => ex switch
    {
        CodexFailure cloud => cloud.Kind,
        WorkerException worker => worker.Failure,
        _ => AdapterFailure.Unavailable
    };

    private async Task SwitchAsync(TableSourceKind source, string format, Action<Binding> open)
    {
        await transitions.WaitAsync();
        try
        {
            ObjectDisposedException.ThrowIf(closed || model.Closed, this);
            await ReleaseAsync();
            if (failed) return;
            Error = null;
            var b = current = new(new(source, checked(++generation)), format,
                new SessionClient(new DecisionClient(connect, clock, timers, Scheduler.DeadlineFor)));
            try
            {
                if (format is not ("east_only" or "hanchan")) throw new ArgumentException();
                open(b);
                model.Bind(b.Session);
                model.SetPresentation(false);
            }
            catch (Exception)
            {
                Error = "目标初始化失败，请重新确认。";
                await ReleaseAsync();
            }
        }
        finally { transitions.Release(); }
    }

    public Task FocusAsync(TableSession session, bool focused)
    {
        if (Session != session) return Task.CompletedTask;
        if (!focused) return StopAsync(session, "目标失焦，请重新绑定。");
        model.SetPresentation(true);
        return Task.CompletedTask;
    }

    public Task PollAsync(TableSession session) => PollSelectedAsync(session, null, null, default);

    internal async Task PollSelectedAsync(TableSession session, ILogBinding? selected, ISessionDisplay? sink,
        CancellationToken token)
    {
        if (current is not { Web: { } flow } b || b.Session != session || !model.Focused) return;
        await b.Busy.WaitAsync();
        try
        {
            if (current != b) return;
            var result = selected == null ? await flow.PollAsync(b.Stop.Token) : await Task.Run(async () =>
            {
                await selected.VerifyPathAsync(token);
                var advice = await flow.PollAsync(token);
                await selected.VerifyPathAsync(token);
                return advice;
            }, token);
            token.ThrowIfCancellationRequested();
            if (current != b) return;
            var snapshot = flow.Snapshot;
            var key = flow.ActiveKey;
            var budget = flow.Budget;
            b.Unconfirmed = flow.Unconfirmed;
            if (b.LastKey is { } previous && previous != key)
                sink?.Revoke(session, previous, flow.Sync == SyncStatus.Desynchronized ? RevocationReason.Reset :
                    snapshot == b.Last ? RevocationReason.Expired : RevocationReason.Superseded);
            // Tail sequence can restart after rotation. Use a separate UI revision.
            if (snapshot != b.Last || key != b.LastKey || flow.Sync != model.Sync)
            {
                b.Last = snapshot;
                b.LastKey = key;
                var revision = ++b.Revision;
                var view = snapshot == null || snapshot.Key != null && key == null
                    ? new TableSnapshot(session, revision, flow.Sync, false)
                    : new TableSnapshot(session, revision, flow.Sync, snapshot.Live, snapshot.State,
                        snapshot.Prefix, snapshot.PrefixComplete, key?.DecisionId, snapshot.Legal, snapshot.Deadline);
                // 089 fixes the MJAI deadline at row.Seen + 5 seconds.
                var seen = budget?.Seen ?? view.Deadline - TimeSpan.FromSeconds(5);
                // The selected reader runs off-dispatcher. Display callbacks only inspect committed state.
                b.Port = selected == null ? Begin(view, seen, b.Stop.Token) :
                    display!.Begin(view, seen, b.Stop.Token, () =>
                        current == b && b.LastKey == view.Key &&
                        budget?.CanPresent(view.Key, clock, token) == true);
            }
            Error = flow.Sync == SyncStatus.Desynchronized ? "日志失同步，等待可信开局。" : null;
            model.Expire();
            if (selected != null) display!.Tick();
            if (result != null && result.Key.Session == session && result.Key == flow.ActiveKey &&
                (selected == null || budget?.CanPresent(result.Key, clock, token) == true))
                Deliver(b.Port, result);
            return;
        }
        catch (Exception) when (selected != null) { throw; }
        catch (Exception) when (current != b) { return; }
        catch (Exception) { model.Clear(); }
        finally { b.Busy.Release(); }
        await StopAsync(session, "日志处理失败，请重新绑定。");
    }

    // A frame is only a health signal. No pixels or inferred events enter the decision path.
    public async Task CheckFrameAsync(TableSession session)
    {
        if (current is not { Frames: { } frames } b || b.Session != session) return;
        try
        {
            if (await frames.ReadAsync(b.Stop.Token) is { Valid: true }) return;
        }
        catch (Exception) when (current != b) { return; }
        catch (Exception) { }
        await StopAsync(session, "窗口或帧失效，请重新绑定。");
    }

    public async Task ObserveAsync(TableSnapshot turn, DecisionContext? context, TimeSpan seen)
    {
        if (current is not { Decisions: { } scheduler } b || b.Session != turn.Session || !model.Focused ||
            turn.Sequence <= b.Revision) return;
        if (turn.Sync != SyncStatus.Synchronized || turn.State?.MatchFormat != b.Format)
        {
            await StopAsync(turn.Session, "观测失同步，请重新绑定。");
            return;
        }
        // Invalidate before waiting for the previous decision to unwind.
        b.Revision = turn.Sequence;
        b.Context = null;
        b.Observation = turn;
        model.Clear();
        scheduler.Cancel();
        await b.Busy.WaitAsync();
        try
        {
            if (current != b || turn.Sequence != b.Revision) return;
            if (context == null || context.Key != turn.Key || !turn.PrefixComplete || turn.Prefix.IsEmpty ||
                context.Prefix.Ended || seen < TimeSpan.Zero || seen > clock.Now ||
                turn.Deadline - seen > TimeSpan.FromSeconds(5))
            {
                Begin(turn.Key == null ? turn : new TableSnapshot(turn.Session, turn.Sequence, turn.Sync, false),
                    seen, b.Stop.Token);
                return;
            }
            b.Context = context;
            var port = Begin(turn, seen, b.Stop.Token);
            if (port == null)
            {
                b.Context = null;
                return;
            }
            var result = await scheduler.DecideAsync(turn, null,
                new Opportunity(context.Window, seen, turn.Deadline, Context: context), b.Stop.Token);
            if (current == b && turn.Sequence == b.Revision)
            {
                if (result != null && result.Key == ActiveKey) Deliver(port, result);
                else
                {
                    b.Context = null;
                    model.Clear();
                }
            }
            return;
        }
        catch (Exception) when (current != b) { return; }
        catch (Exception) { model.Clear(); }
        finally { b.Busy.Release(); }
        await StopAsync(turn.Session, "决策失败，请重新绑定。");
    }

    public Task StopAsync(TableSession session) => StopAsync(session, null);

    private async Task StopAsync(TableSession session, string? message)
    {
        await transitions.WaitAsync();
        try
        {
            if (Session != session) return;
            Error = message;
            await ReleaseAsync();
        }
        finally { transitions.Release(); }
    }

    private async Task ReleaseAsync()
    {
        if (current is not { } b) return;
        current = null;
        void Attempt(System.Action action)
        {
            try { action(); }
            catch (Exception) { failed = true; }
        }
        Attempt(model.Unbind);
        Attempt(() => model.SetPresentation(false, paused: true));
        Attempt(b.Stop.Cancel);
        Attempt(() => b.Subscription?.Dispose());
        Attempt(() => b.Regions?.Invalidate());
        await b.Busy.WaitAsync();
        try
        {
            b.Context = null;
            b.Observation = b.Last = null;
            Attempt(() => b.Decisions?.Dispose());
            foreach (var resource in new IAsyncDisposable?[] { b.Web, b.Frames, b.Worker, b.Client })
            {
                try { if (resource != null) await resource.DisposeAsync(); }
                catch (Exception) { failed = true; }
            }
            b.Stop.Dispose();
            if (failed) Error = "资源释放失败，已暂停。请退出应用。";
        }
        finally { b.Busy.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        await transitions.WaitAsync();
        try
        {
            if (closed) return;
            closed = true;
            await ReleaseAsync();
            display?.Dispose();
            model.Dispose();
        }
        finally { transitions.Release(); }
    }

    // Flow can detach a cancelled decision. Drain any RPC before admitting the next source.
    private sealed class SessionClient(DecisionClient client) : ICodexClient, IAsyncDisposable
    {
        private readonly Lock gate = new();
        private readonly HashSet<Task<Answer>> pending = [];
        private bool closing;

        private Task warm = Task.CompletedTask;

        public void Warm(TimeSpan deadline, CancellationToken token)
        {
            warm = Task.Run(async () =>
            {
                try { await client.WarmupAsync(deadline, token); }
                catch (Exception) { /* The first decision may still cold-connect within its own budget. */ }
            });
        }

        public async ValueTask<Answer> AskAsync(Request request, CancellationToken token)
        {
            await warm.WaitAsync(token).ConfigureAwait(false);
            Task<Answer> task;
            lock (gate)
            {
                ObjectDisposedException.ThrowIf(closing, this);
                task = client.AskAsync(request, token).AsTask();
                pending.Add(task);
            }
            try { return await task.ConfigureAwait(false); }
            finally { lock (gate) pending.Remove(task); }
        }

        public async ValueTask DisposeAsync()
        {
            Task[] drain;
            lock (gate)
            {
                closing = true;
                drain = [warm, .. pending];
            }
            client.Dispose();
            // Scheduler classifies request failures. Here only completion matters.
            await Task.WhenAll(drain).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private sealed class Binding(TableSession session, string format, SessionClient client)
    {
        public readonly TableSession Session = session;
        public readonly string Format = format;
        public readonly SessionClient Client = client;
        public readonly CancellationTokenSource Stop = new();
        public readonly SemaphoreSlim Busy = new(1);
        public bool Unconfirmed;
        public Flow? Web;
        public TableSnapshot? Last, Observation;
        public DecisionKey? LastKey;
        public long Revision = -1;
        public IAdviceView? Port;
        public LatestFrameSource? Frames;
        public SteamRegions? Regions;
        public IDisposable? Subscription;
        public Scheduler? Decisions;
        public ILocalWorker? Worker;
        public DecisionContext? Context;

        public ReplayContext? ReplayFor(TableSnapshot turn)
        {
            if (Stop.IsCancellationRequested || turn != Observation || Context is not { } context ||
                turn.Key != context.Key || context.Key.Session != Session ||
                context.Prefix.DecisionId != context.Key.DecisionId || !context.Prefix.Events.SequenceEqual(turn.Prefix))
                return null;
            return new(context.Key, context.Prefix.Opening,
                [.. context.Prefix.Markers.Select(m => new Akagi.Marker(m.AfterEvents, m.Kind, m.Actor, m.Tile))]);
        }
    }

    public static async Task<ReplayReport> ReplayAsync(string format, int version, int seed, IClock clock,
        CancellationToken token = default)
    {
        var diagnostics = new Diagnostics(version);
        var replay = new OfflineReplay(clock, new SeededDecision(seed), diagnostics);
        await using var source = new Simulation(SyntheticMatch.Rows(format, clock),
            new(TableSourceKind.AkagiLog, 1), "synthetic", format, clock);
        await foreach (var _ in replay.RunAsync(source, token)) { }
        return diagnostics.Report();
    }
}
