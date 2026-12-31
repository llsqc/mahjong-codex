using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Discovery;
using MahjongCodex.App.Runtime.Sessions;
using MahjongCodex.Codex;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.App.Tests.Task223;

public sealed class LifecycleTests : IAsyncLifetime, ISessionDisplay
{
    private readonly ManualClock clock = new();
    private readonly SyntheticDiscovery discovery = new();
    private readonly ConcurrentQueue<(TableSession Table, DecisionKey? Key, RevocationReason Reason)> revoked = [];
    private readonly ConcurrentQueue<DecisionKey> shown = [];
    private volatile DisplaySnapshot last = new();
    private readonly string root, file, home;
    private readonly string[] rows;
    private readonly SyntheticSession session;
    private Transport peer = new();
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(8);

    public LifecycleTests()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir.Name != "dotnet") dir = dir.Parent!;
        home = Path.Combine(dir.Parent!.FullName, "scratch", "Task223", Guid.NewGuid().ToString("N"));
        root = Path.Combine(home, "logs");
        file = Path.Combine(Directory.CreateDirectory(Path.Combine(root, "synthetic")).FullName, "inspector.jsonl");
        rows = Fixtures.Load()["match.repeated_east_only"].Input.GetProperty("rows").EnumerateArray()
            .Select(r => JsonSerializer.Serialize(r.GetProperty("data")) + "\n").ToArray();
        File.WriteAllText(file, string.Concat(rows.Take(2)));
        session = Create(() => peer);
    }

    private SyntheticSession Create(Func<ISimulatedTransport> connect, bool warmup = false)
    {
        var result = new SyntheticSession(new(clock, TimeProvider.System, connect), warmup);
        result.AttachDisplay(Path.Combine(home, "isolated.json"), this);
        return result;
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync()
    {
        await session.DisposeAsync();
        Directory.Delete(home, true);
    }

    void IDisplaySink.Present(DisplaySnapshot snapshot)
    {
        if (snapshot.Turn?.Primary is { } p) shown.Enqueue(p.Key);
        last = snapshot;
    }

    void ISessionDisplay.Revoke(TableSession table, DecisionKey? key, RevocationReason reason) =>
        revoked.Enqueue((table, key, reason));

    private async Task<ILogBinding> SelectAsync() =>
        await discovery.BindAsync(Assert.Single(await discovery.DiscoverAsync(root, default)).Id, default);

    private async Task<TableSession> Start(string format = "east_only", CancellationToken token = default) =>
        await session.StartAsync(await SelectAsync(), format, token);

    private static async Task Until(Func<bool> check)
    {
        using var limit = new CancellationTokenSource(Limit);
        while (!check()) await Task.Delay(10, limit.Token);
    }

    private void Append(params int[] indices) =>
        File.AppendAllText(file, string.Concat(indices.Select(i => rows[i])));

    private void Fresh(params int[] indices) =>
        File.AppendAllText(file, string.Concat(indices.Select((i, n) =>
        {
            var data = JsonNode.Parse(rows[i])!;
            data["ts_ms"] = 5000 + n;
            return data.ToJsonString() + "\n";
        })));

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task EarlyReplyAndGameEnd(string format)
    {
        var table = await Start(format);
        Append(3, 2);
        await Until(() => last.Turn?.Primary != null);
        var key = last.Turn!.Key;
        Assert.Equal(AdviceSource.Cloud, last.Turn.Primary!.Source);
        Assert.Equal(format, peer.Request.GetProperty("state").GetProperty("match_format").GetString());
        File.AppendAllText(file, """
            {"kind":"mjai_event","ts_ms":1500,"event":{"type":"ryukyoku"}}
            {"kind":"mjai_event","ts_ms":1600,"event":{"type":"end_kyoku"}}
            {"kind":"mjai_event","ts_ms":1700,"event":{"type":"end_game"}}
            """ + "\n");
        await Until(() => last.Sync == SyncStatus.Waiting && last.Turn == null);
        Assert.Contains((table, key, RevocationReason.Superseded), revoked);
        Assert.Null(last.Position);
        Fresh(0, 1, 2, 3);
        await Until(() => last.Turn?.Primary != null);
        Assert.NotEqual(key, last.Turn!.Key);
        Assert.Equal(2, peer.Turns);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HistoryOnlyRebuilds(bool partial)
    {
        File.AppendAllText(file, partial ? rows[2][..15] : rows[2] + rows[3]);
        await Start();
        if (partial) File.AppendAllText(file, rows[2][15..] + rows[3]);
        await Until(() => last.Sync == SyncStatus.Synchronized);
        Append(4);
        await Until(() => last.Position?.Hand.Length == 13);
        Assert.Empty(shown);
        Assert.Equal(0, peer.Turns);
    }

    [Fact]
    public async Task SameDecisionDifferentGeneration()
    {
        var old = peer;
        old.Hold = true;
        var first = await Start();
        Append(2, 3);
        await old.Started.Task.WaitAsync(Limit);
        var other = new Transport();
        peer = other;
        var second = await Start("hanchan").WaitAsync(Limit);
        Assert.True(old.Cancelled && old.Stopped.Task.IsCompleted);
        old.Late.SetResult(null);
        Assert.Contains((first, null, RevocationReason.Stopped), revoked);
        await session.StopAsync(first);
        Assert.Equal(second, session.Current);
        Assert.Null(last.Turn);
        Assert.Empty(shown);
        await session.StopAsync(second);
        File.WriteAllText(file, rows[0] + rows[1]);
        var third = await Start();
        Append(2, 3);
        await Until(() => last.Turn?.Primary != null);
        Assert.Equal(old.Request.GetProperty("decision_id").GetString(), last.Turn!.Key.DecisionId);
        Assert.All(shown, k => Assert.Equal(third, k.Session));
    }

    [Fact]
    public async Task LateReferenceAndExpiry()
    {
        var table = await Start();
        Append(2);
        await Until(() => last.Status == "参考未确认");
        var key = last.Turn!.Key;
        clock.AdvanceBy(TimeSpan.FromMilliseconds(3500));
        Append(3);
        await Task.Delay(150);
        Assert.Equal("参考未确认", last.Status);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(1001));
        await Until(() => revoked.Contains((table, key, RevocationReason.Expired)) && last.Turn == null);
        Assert.Equal(0, peer.Turns);
    }

    [Fact]
    public async Task DamagedRowRequiresOpening()
    {
        var table = await Start();
        Append(2, 3);
        await Until(() => last.Turn?.Primary != null);
        var key = last.Turn!.Key;
        File.AppendAllText(file, "{broken\n");
        Append(1, 2, 3);
        await Until(() => last.Sync == SyncStatus.Desynchronized);
        Assert.Contains((table, key, RevocationReason.Reset), revoked);
        Assert.Equal(1, peer.Turns);
        Fresh(0, 1, 2, 3);
        await Until(() => last.Turn?.Primary != null);
        Assert.NotEqual(key, last.Turn!.Key);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RotationRequiresNewSelection(bool truncate)
    {
        var table = await Start();
        Append(2);
        await Until(() => last.Turn != null);
        if (!truncate) File.Move(file, file + ".old");
        File.WriteAllText(file, truncate ? "" : string.Concat(rows.Take(4)));
        await Until(() => session.Current == null);
        await session.StopAsync(table);
        Assert.Contains((table, null, RevocationReason.Disconnected), revoked);
        Assert.Null(last.Turn);
        Assert.Equal(0, peer.Turns);
        File.WriteAllText(file, rows[0] + rows[1]);
        Assert.NotEqual(table, await Start());
        Append(2, 3);
        await Until(() => last.Turn?.Primary != null);
    }

    [Fact]
    public async Task LifetimeAndClose()
    {
        using var lifetime = new CancellationTokenSource();
        var table = await Start(token: lifetime.Token);
        Append(2, 3);
        await Until(() => last.Turn?.Primary != null);
        lifetime.Cancel();
        await Until(() => session.Current == null);
        await session.StopAsync(table);
        Assert.True(peer.Stopped.Task.IsCompleted);
        Assert.Null(last.Turn);
        await Start();
        await session.DisposeAsync();
        Assert.Null(session.Current);
        var binding = await SelectAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.StartAsync(binding, "east_only", default));
        await Assert.ThrowsAsync<IOException>(async () => await binding.VerifyPathAsync(default));
    }

    [Fact]
    public async Task CancelledStartConsumesSelection()
    {
        var binding = await SelectAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            session.StartAsync(binding, "east_only", new CancellationToken(true)));
        await Assert.ThrowsAsync<IOException>(async () => await binding.VerifyPathAsync(default));
        Assert.Null(session.Current);
    }

    [Fact]
    public async Task PendingReplyDoesNotBlockDiscard()
    {
        peer.Hold = true;
        await Start();
        Append(2, 3);
        await peer.Started.Task.WaitAsync(Limit);
        Append(4);
        await Until(() => last.Position?.Hand.Length == 13 && peer.Cancelled);
        peer.Late.SetResult(null);
        Assert.Null(last.Turn);
        Assert.Empty(shown);
    }

    [Fact]
    public async Task PendingReplyCannotOutliveBudget()
    {
        peer.Hold = true;
        await Start();
        Append(2, 3);
        await peer.Started.Task.WaitAsync(Limit);
        await Until(() => last.Turn != null);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(4501));
        peer.Late.SetResult(null);
        await Until(() => last.Turn == null);
        Assert.Empty(shown);
    }

    [Fact]
    public async Task ConflictingEarlyRepliesRemainUnconfirmed()
    {
        await Start();
        var conflict = JsonNode.Parse(rows[3])!;
        conflict["action"]!["pai"] = "9m";
        File.AppendAllText(file, rows[3] + conflict.ToJsonString() + "\n" + rows[2]);
        await Until(() => last.Status == "参考未确认");
        Append(4);
        await Until(() => last.Position?.Hand.Length == 13);
        Assert.Equal(0, peer.Turns);
        Assert.Empty(shown);
    }

    private sealed class HangingPeer : ISimulatedTransport
    {
        public readonly TaskCompletionSource Reading = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Closed;
        public Task WriteAsync(string line, CancellationToken token) => Task.CompletedTask;
        public async Task<string?> ReadAsync(CancellationToken token)
        {
            Reading.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
            return null;
        }

        public void Dispose() => Closed = true;
    }

    [Fact]
    public async Task StopDrainsHangingWarmup()
    {
        var hanging = new HangingPeer();
        await using var warm = Create(() => hanging, true);
        var table = await warm.StartAsync(await SelectAsync(), "east_only", default).WaitAsync(Limit);
        await hanging.Reading.Task.WaitAsync(Limit);
        Append(2);
        await Until(() => last.Turn != null);
        await warm.StopAsync(table).WaitAsync(Limit);
        Assert.True(hanging.Closed);
        Assert.Null(last.Turn);
        Assert.Empty(shown);
    }

    [Fact]
    public async Task SimulatedFailureFallsBackAndReconnects()
    {
        int attempts = 0;
        await using var reconnect = Create(() =>
            Interlocked.Increment(ref attempts) == 1 ? throw new IOException() : peer);
        await reconnect.StartAsync(await SelectAsync(), "east_only", default);
        Append(2, 3);
        await Until(() => last.Turn?.Primary?.Source == AdviceSource.Akagi);
        var first = last.Turn!.Key;
        Append(4, 5, 6, 7, 8, 9, 10, 11, 12, 13);
        await Until(() => last.Turn?.Primary?.Source == AdviceSource.Cloud);
        Assert.NotEqual(first, last.Turn!.Key);
        Assert.Equal(2, attempts);
        Assert.Equal(1, peer.Turns);
    }

    [Fact]
    public async Task WarmupIsOptionalAndReused()
    {
        int connects = 0;
        await using var warm = Create(() => { Interlocked.Increment(ref connects); return peer; }, true);
        await warm.StartAsync(await SelectAsync(), "east_only", default);
        await Until(() => Volatile.Read(ref connects) == 1);
        Assert.Equal(0, peer.Turns);
        Append(2, 3);
        await Until(() => last.Turn?.Primary != null);
        Assert.Equal(1, connects);
        Assert.Equal(1, peer.Turns);
    }
}
