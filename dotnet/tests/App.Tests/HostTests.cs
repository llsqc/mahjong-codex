using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text.Json;
using MahjongCodex.Akagi;
using MahjongCodex.Desktop;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Parity;
using MahjongCodex.Replay;
using MahjongCodex.Vision;
using Xunit;

namespace MahjongCodex.App.Tests;

public sealed class HostTests : IAsyncLifetime
{
    private const string Format = "east_only";
    private static readonly WindowId Target = new(42, 1, 2, 1);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
    private readonly ManualClock clock = new();
    private readonly Queue<System.Action> queue = [];
    private readonly ShellViewModel model;
    private readonly OfflineHost host;
    private readonly string path;
    private readonly string[] rows;
    private Transport peer = new();
    private Subscription subscription = new();
    private LatestFrameSource frames = null!;
    private Worker worker = null!;

    public HostTests()
    {
        model = new(clock, queue.Enqueue);
        host = new(model, clock, TimeProvider.System, () => peer.Stopped.Task.IsCompleted ? peer = new Transport() : peer);
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root.Name != "dotnet") root = root.Parent!;
        var folder = Directory.CreateDirectory(Path.Combine(root.Parent!.FullName, "scratch", "logs", Guid.NewGuid().ToString("N")));
        path = Path.Combine(folder.FullName, "inspector.jsonl");
        rows = Fixtures.Load()["match.repeated_" + Format].Input.GetProperty("rows").EnumerateArray()
            .Select(r => JsonSerializer.Serialize(r.GetProperty("data")) + "\n").ToArray();
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync()
    {
        await host.DisposeAsync();
        File.Delete(path);
        Directory.Delete(Path.GetDirectoryName(path)!);
    }

    private void Flush()
    {
        while (queue.TryDequeue(out var action)) action();
    }

    private async Task<TableSession> Log()
    {
        File.WriteAllText(path, string.Concat(rows.Take(2)));
        await host.BindLogAsync(path, Format);
        var session = Assert.IsType<TableSession>(host.Session);
        Assert.Equal(SyncStatus.Waiting, model.Sync);
        Assert.False(model.Focused);
        await host.FocusAsync(session, true);
        File.AppendAllText(path, string.Concat(rows.Skip(2).Take(2)));
        await host.PollAsync(session);
        return session;
    }

    private async Task FinishLog(TableSession session)
    {
        using var timeout = new CancellationTokenSource(Limit);
        while (host.Pending)
        {
            await Task.Delay(1, timeout.Token);
            await host.PollAsync(session);
        }
        Assert.NotEmpty(queue);
    }

    private async Task<TableSession> Vision()
    {
        await host.BindVisionAsync(Target, Format, source => { frames = source; return subscription = new(); },
            lookup => worker = new(lookup));
        var session = Assert.IsType<TableSession>(host.Session);
        Assert.Null(model.Panel);
        Assert.Equal(SyncStatus.Waiting, model.Sync);
        await host.FocusAsync(session, true);
        return session;
    }

    // Build an independent structured fixture, never consume the host's log or its prefix.
    private (TableSnapshot Turn, DecisionContext Context) Fixture(TableSession session)
    {
        var tracker = new Tracker(new(TableSourceKind.AkagiLog, 99), "web-1", Format);
        var sample = SyntheticMatch.Rows(Format, clock).Take(3).Select(tracker.Feed).ToArray()[^1];
        var turn = new TableSnapshot(session, sample.Sequence, sample.Sync, true, sample.State,
            sample.Prefix, true, sample.Key!.DecisionId, sample.Legal, sample.Deadline);
        return (turn, tracker.Context! with { Key = turn.Key! });
    }

    [Fact]
    public void StartupHasNoLiveTarget()
    {
        Assert.NotNull(StartupPolicy.Check(Architecture.X86));
        Assert.Null(StartupPolicy.Check(Architecture.X64));
        var settings = StartupPolicy.Settings();
        Assert.Equal(-1, settings.SourceIndex);
        Assert.Equal("未就绪", settings.SteamStatus);
        Assert.Equal("未就绪", settings.LogStatus);
        Assert.Throws<SettingsException>(() => settings.Confirm());
        foreach (var source in Enum.GetValues<TableSourceKind>())
            Assert.Contains("关闭", StartupPolicy.Disabled(source));
    }

    [Fact]
    public async Task BothDirectionsRejectQueuedSameId()
    {
        var log = await Log();
        await FinishLog(log);
        var id = host.ActiveKey!.DecisionId;
        var vision = await Vision();
        var (turn, context) = Fixture(vision);
        Assert.Equal(id, turn.Key!.DecisionId);
        await host.ObserveAsync(turn, context, clock.Now);
        Assert.Equal(context.Prefix.Opening, worker.Replay!.Opening);
        Assert.Equal(turn.Key, worker.Replay.Key);
        queue.Dequeue()();
        Assert.Null(model.Panel);
        Assert.NotEmpty(queue);
        var next = await Log();
        Assert.True(worker.Disposed && subscription.Disposed);
        Assert.Null(worker.Lookup(turn));
        Assert.True(next.Generation > vision.Generation && vision.Generation > log.Generation);
        await host.FocusAsync(log, false);
        await host.ObserveAsync(turn, context, clock.Now);
        Flush();
        Assert.Null(model.Panel);
        Assert.Equal(next, host.Session);
        await FinishLog(next);
        Flush();
        Assert.Contains("Codex", model.Panel!.Attribution);
        Assert.Equal(1, peer.Turns);
        await host.FocusAsync(next, false);
        Assert.Null(model.Panel);
        Assert.Null(host.Session);
    }

    [Fact]
    public async Task RotationAndExpiryClearEvenOnEmptyPoll()
    {
        var log = await Log();
        await FinishLog(log);
        Flush();
        Assert.NotNull(model.Panel);
        File.WriteAllText(path, "");
        await host.PollAsync(log);
        Assert.Null(model.Panel);
        Assert.Null(host.ActiveKey);
        Assert.Equal(SyncStatus.Desynchronized, model.Sync);
        Assert.NotNull(host.Error);
        log = await Log();
        await FinishLog(log);
        Flush();
        Assert.NotNull(model.Panel);
        clock.AdvanceBy(TimeSpan.FromSeconds(5));
        await host.PollAsync(log);
        Assert.Null(model.Panel);
        Assert.False(model.HasTurn);
    }

    [Fact]
    public async Task SwitchingCancelsPendingTransportAndLateData()
    {
        peer.Hold = true;
        await Log();
        await peer.Started.Task.WaitAsync(Limit);
        Assert.True(host.Pending);
        await Vision();
        Assert.True(peer.Cancelled && peer.Stopped.Task.IsCompleted);
        peer.Late.SetResult("{}");
        Flush();
        Assert.Null(model.Panel);
        Assert.Null(host.ActiveKey);
    }

    [Theory]
    [InlineData(Visibility.Visible)]
    [InlineData(Visibility.Lost)]
    public async Task InvalidFrameRevokesAndReleases(Visibility state)
    {
        var session = await Vision();
        var (turn, context) = Fixture(session);
        await host.ObserveAsync(turn, context, clock.Now);
        Flush();
        Assert.NotNull(model.Panel);
        var handle = new Handle();
        var info = new WindowInfo(Target, state, new(0, 0, 100, 100), 96);
        frames.Publish(info, info, handle);
        await host.CheckFrameAsync(session);
        Assert.Null(model.Panel);
        Assert.True(model.Paused);
        Assert.Null(host.Session);
        Assert.Null(host.Snapshot);
        Assert.Equal(1, handle.Releases);
        Assert.True(subscription.Disposed && worker.Disposed);
        Assert.Null(worker.Lookup(turn));
        Assert.NotNull(host.Error);
    }

    [Fact]
    public async Task ContextFromPreviousBindingCannotSupplyReference()
    {
        var first = await Vision();
        var (_, stale) = Fixture(first);
        var next = await Vision();
        var (turn, _) = Fixture(next);
        Assert.Equal(stale.Key.DecisionId, turn.Key!.DecisionId);
        await host.ObserveAsync(turn, stale, clock.Now);
        Assert.Null(host.ActiveKey);
        Assert.False(model.HasTurn);
        Assert.False(worker.Started.Task.IsCompleted);
        Assert.False(peer.Started.Task.IsCompleted);
    }

    [Fact]
    public async Task NewSnapshotImmediatelyRevokesPendingDecision()
    {
        var session = await Vision();
        var (turn, context) = Fixture(session);
        worker.Hold = true;
        var previous = host.ObserveAsync(turn, context, clock.Now);
        await worker.Started.Task.WaitAsync(Limit);
        await host.ObserveAsync(new(session, turn.Sequence + 1, SyncStatus.Synchronized, true, turn.State),
            null, clock.Now).WaitAsync(Limit);
        await previous.WaitAsync(Limit);
        Flush();
        Assert.True(await worker.Cancelled.Task.WaitAsync(Limit));
        Assert.Null(host.ActiveKey);
        Assert.Null(model.Panel);
        Assert.False(model.HasTurn);
        Assert.Equal(session, host.Session);
    }

    [Fact]
    public async Task ExitDrainsTransport()
    {
        peer.Hold = true;
        await Log();
        await peer.Started.Task.WaitAsync(Limit);
        await host.DisposeAsync();
        Assert.True(peer.Cancelled && peer.Stopped.Task.IsCompleted);
        peer.Late.SetResult(null);
        Assert.True(model.Closed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => host.BindLogAsync(path, Format));
    }

    [Fact]
    public async Task ExitReleasesQueuedHandle()
    {
        await Vision();
        var handle = new Handle();
        var info = new WindowInfo(Target, Visibility.Visible, new(0, 0, 100, 100), 96);
        frames.Publish(info, info, handle);
        await host.DisposeAsync();
        Assert.Equal(1, handle.Releases);
        Assert.True(subscription.Disposed && worker.Disposed);
    }

    [Fact]
    public async Task MissingContextNeverStartsAnalysis()
    {
        var session = await Vision();
        var (turn, _) = Fixture(session);
        await host.ObserveAsync(turn, null, clock.Now);
        Assert.Null(worker.Replay);
        Assert.False(model.HasTurn);
        Assert.False(peer.Started.Task.IsCompleted);
        await host.ObserveAsync(new(session, 4, SyncStatus.Desynchronized, false), null, clock.Now);
        Assert.Null(host.Session);
        Assert.True(model.Paused);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExitOrSwitchCancelsWorkerAndFrameRead(bool exit)
    {
        var session = await Vision();
        var (turn, context) = Fixture(session);
        worker.Hold = true;
        var read = host.CheckFrameAsync(session);
        var decision = host.ObserveAsync(turn, context, clock.Now);
        await worker.Started.Task.WaitAsync(Limit);
        if (exit) await host.DisposeAsync();
        else await Log();
        await Task.WhenAll(read, decision).WaitAsync(Limit);
        Assert.True(worker.Cancelled.Task.IsCompletedSuccessfully && worker.Disposed && subscription.Disposed);
        Assert.True(await worker.Cancelled.Task);
        Assert.Equal(exit, model.Closed);
        Flush();
        Assert.Null(model.Panel);
        await host.DisposeAsync();
        Assert.True(model.Closed);
        Assert.Null(host.Session);
    }

    [Fact]
    public async Task ReleaseFailureBlocksFurtherBindsButStillClosesWorker()
    {
        await Vision();
        subscription.Fail = true;
        await host.BindLogAsync(path, Format);
        Assert.True(worker.Disposed);
        Assert.Null(host.Session);
        Assert.True(model.Paused);
        Assert.Contains("释放失败", host.Error);
        await host.BindVisionAsync(Target, Format, _ => throw new Exception(), _ => throw new Exception());
        Assert.Null(host.Session);
        Assert.Contains("释放失败", host.Error);
    }

    [Fact]
    public async Task PartialOpenFailureCleansSubscriptionAndRedactsDetails()
    {
        await host.BindVisionAsync(Target, Format, _ => subscription, _ => throw new Exception("private"));
        Assert.True(subscription.Disposed);
        Assert.Null(host.Session);
        Assert.DoesNotContain("private", host.Error!);
        await Log();
        Assert.Null(host.Error);
    }

    [Theory]
    [InlineData("east_only", 15)]
    [InlineData("hanchan", 27)]
    public async Task IndependentReplay(string format, int count)
    {
        var report = await OfflineHost.ReplayAsync(format, 96, 7, clock);
        Assert.Equal(count, report.Turns.Length);
        Assert.Equal(0, report.Overall.Failed);
        Assert.Equal(0, report.SourceFailures);
        Assert.Null(host.Session);
    }

    private sealed class Subscription : IDisposable
    {
        public bool Disposed, Fail;
        public void Dispose()
        {
            Disposed = true;
            if (Fail) throw new IOException();
        }
    }

    private sealed class Handle : IFrameHandle
    {
        public int Releases;
        public Size Surface => new(100, 100);
        public ValueTask<ImmutableArray<byte>?> CopyBgrAsync(PixelRect local, CancellationToken token) => new((ImmutableArray<byte>?)null);
        public void Dispose() => Releases++;
    }

    private sealed class Worker(Func<TableSnapshot, ReplayContext?> lookup) : ILocalWorker
    {
        public readonly Func<TableSnapshot, ReplayContext?> Lookup = lookup;
        public ReplayContext? Replay;
        public bool Disposed, Hold;
        public readonly TaskCompletionSource<bool> Cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async ValueTask<BoundReference?> AnalyzeAsync(TableSnapshot turn, CancellationToken token)
        {
            Replay = Lookup(turn);
            Started.SetResult();
            if (Hold)
            {
                try { await Task.Delay(Timeout.Infinite, token); }
                finally { Cancelled.SetResult(token.IsCancellationRequested); }
            }
            return new(turn.Key!, ReferenceSource.LocalWorker, Reference.FromJson(JsonSerializer.Serialize(
                new { decision_id = turn.Key!.DecisionId, action_id = "a1", ranked = new[] { "a1" } })));
        }
        public async ValueTask DisposeAsync()
        {
            if (Hold && Started.Task.IsCompleted) await Cancelled.Task.WaitAsync(Limit);
            Disposed = true;
        }
    }

}
