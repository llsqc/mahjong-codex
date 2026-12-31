using MahjongCodex.Codex;
using MahjongCodex.Decision;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.WebFlow.Tests;

public sealed class FlowTests : IAsyncLifetime
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    private readonly ManualClock clock = new();
    private readonly Peer peer = new();
    private readonly string path;
    private readonly DecisionClient client;
    private Flow flow = null!;
    private string[] rows = [];
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    public FlowTests()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root.Name != "dotnet") root = root.Parent!;
        var folder = Directory.CreateDirectory(Path.Combine(root.Parent!.FullName, "scratch", "logs", Guid.NewGuid().ToString("N")));
        path = Path.Combine(folder.FullName, "inspector.jsonl");
        client = new(() => peer, clock, TimeProvider.System, Scheduler.DeadlineFor);
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync()
    {
        if (flow != null) await flow.DisposeAsync();
        client.Dispose();
        File.Delete(path);
        Directory.Delete(Path.GetDirectoryName(path)!);
    }

    private void Open(string format = "east_only", int history = 0, bool half = false)
    {
        rows = Cases["match.repeated_" + format].Input.GetProperty("rows").EnumerateArray()
            .Select(r => r.GetProperty("data").GetRawText().Replace("\r", "").Replace("\n", "") + "\n").ToArray();
        File.WriteAllText(path, string.Concat(rows.Take(history)) + (half ? rows[history][..15] : ""));
        flow = new(path, new(TableSourceKind.AkagiLog, 7), format, clock, TimeProvider.System, client,
            ex => ex is CodexFailure failure ? failure.Kind : AdapterFailure.Unavailable);
    }

    private void Add(int first, int count) => File.AppendAllText(path, string.Concat(rows.Skip(first).Take(count)));

    private async Task<Advice> Result()
    {
        using var timeout = new CancellationTokenSource(Limit);
        do
        {
            if (await flow.PollAsync(timeout.Token) is { } result) return result;
            Assert.True(flow.IsPending, $"sync={flow.Sync} active={flow.ActiveKey} turns={peer.Turns}");
            await Task.Delay(1, timeout.Token);
        } while (true);
    }

    private async Task Silent()
    {
        Assert.Null(await flow.PollAsync());
        Assert.False(flow.IsPending);
        Assert.Equal(0, peer.Turns);
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task TwoTurns(string format)
    {
        Open(format, 2);
        Add(2, 1);
        await Silent();
        clock.AdvanceBy(TimeSpan.FromMilliseconds(250));
        Add(3, 1);
        var first = await Result();
        Assert.Equal(AdviceSource.Cloud, first.Source);
        Assert.Equal("a2", first.Action.Id);
        Assert.Equal("a1", first.Reference!.Value.ActionId);
        Assert.Equal(ReferenceSource.BotReaction, first.Reference.Source);
        Assert.Equal("web-1/1/2", first.Key.DecisionId);
        Assert.Equal(first.Key, flow.ActiveKey);
        Assert.Equal(first.Key.DecisionId, peer.Request.GetProperty("decision_id").GetString());
        Assert.Equal(format, peer.Request.GetProperty("state").GetProperty("match_format").GetString());
        Assert.Equal(TimeSpan.FromMilliseconds(250), first.Elapsed);
        Assert.DoesNotContain("inspector", peer.Request.GetRawText());
        Assert.DoesNotContain("ts_ms", peer.Request.GetRawText());
        Add(3, 1);
        Assert.Null(await flow.PollAsync());
        Add(4, 9);
        Assert.Null(await flow.PollAsync());
        Assert.False(flow.IsPending);
        Assert.Equal(1, peer.Turns);
        Add(13, 1);
        var second = await Result();
        Assert.Equal("web-1/1/10", second.Key.DecisionId);
        Assert.Equal(AdviceSource.Cloud, second.Source);
        Assert.Equal(2, peer.Turns);
        Assert.Null(await flow.PollAsync());
    }

    [Fact]
    public async Task EarlyAndSplit()
    {
        Open();
        Add(0, 2);
        Add(3, 1);
        File.AppendAllText(path, rows[2][..15]);
        await Silent();
        File.AppendAllText(path, rows[2][15..]);
        Assert.Equal(AdviceSource.Cloud, (await Result()).Source);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(2, true)]
    public async Task History(int count, bool half)
    {
        Open(history: count, half: half);
        if (half) File.AppendAllText(path, rows[2][15..] + rows[3]);
        await Silent();
        Assert.Equal(14, flow.Snapshot!.State!.Hand.Length);
        Assert.Null(flow.ActiveKey);
    }

    [Fact]
    public async Task AlreadyPlayedInBatch()
    {
        Open();
        Add(0, 5);
        await Silent();
        Assert.Null(flow.ActiveKey);
        Assert.Equal(13, flow.Snapshot!.State!.Hand.Length);
    }

    [Fact]
    public async Task WrongTrigger()
    {
        Open();
        Add(0, 3);
        File.AppendAllText(path, rows[3].Replace("5pr", "6p"));
        await Silent();
        Assert.NotNull(flow.ActiveKey);
    }

    [Fact]
    public async Task WrongDecisionFallsBack()
    {
        Open();
        peer.WrongId = true;
        Add(0, 4);
        var result = await Result();
        Assert.Equal(AdviceSource.Akagi, result.Source);
        Assert.Equal("invalid", result.FallbackReason);
        Assert.Equal("a1", result.Action.Id);
    }

    [Fact]
    public async Task LateReference()
    {
        Open();
        Add(0, 3);
        await Silent();
        clock.AdvanceBy(TimeSpan.FromMilliseconds(3500));
        Add(3, 1);
        await Silent();
        clock.AdvanceTo(TimeSpan.FromSeconds(5));
        await Silent();
        Assert.Null(flow.ActiveKey);
    }

    private async Task Hold()
    {
        Open();
        peer.Hold = true;
        Add(0, 4);
        Assert.Null(await flow.PollAsync());
        await peer.Started.Task.WaitAsync(Limit);
    }

    [Theory]
    [InlineData("played")]
    [InlineData("desync")]
    [InlineData("expired")]
    [InlineData("closed")]
    [InlineData("rotate")]
    public async Task Revoke(string reason)
    {
        await Hold();
        switch (reason)
        {
            case "played": Add(4, 1); break;
            case "desync": Add(5, 1); break;
            case "expired": clock.AdvanceTo(TimeSpan.FromSeconds(5)); break;
            case "closed": await flow.DisposeAsync(); break;
            case "rotate": File.WriteAllText(path, ""); break;
        }
        Assert.Null(await flow.PollAsync());
        Assert.Null(flow.ActiveKey);
        await peer.Stopped.Task.WaitAsync(Limit);
        peer.Late.SetResult("{}");
        Assert.Null(await flow.PollAsync());
        if (reason is "desync" or "rotate")
        {
            Assert.Equal(SyncStatus.Desynchronized, flow.Sync);
            Add(0, 4);
            Assert.Null(await flow.PollAsync());
            Assert.False(flow.IsPending);
            Assert.Null(flow.ActiveKey);
        }
        Assert.Equal(1, peer.Turns);
    }

    [Fact]
    public async Task Timeout()
    {
        await Hold();
        clock.AdvanceTo(TimeSpan.FromMilliseconds(3500));
        peer.Late.SetResult("{}");
        var result = await Result();
        Assert.Equal(AdviceSource.Akagi, result.Source);
        Assert.Equal("timeout", result.FallbackReason);
        Assert.Equal("a1", result.Action.Id);
        Assert.Null(await flow.PollAsync());
    }

    [Fact]
    public async Task NoOpening()
    {
        Open();
        Add(2, 2);
        await Silent();
        Assert.Null(flow.ActiveKey);
        Assert.Null(flow.Snapshot);
    }

    private void Fresh(int index, int stamp)
    {
        var data = System.Text.Json.Nodes.JsonNode.Parse(rows[index])!;
        data["ts_ms"] = stamp;
        File.AppendAllText(path, data.ToJsonString() + "\n");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NextHand(bool replay)
    {
        Open();
        Add(0, 4);
        var first = await Result();
        File.AppendAllText(path, """
            {"kind":"mjai_event","ts_ms":1500,"event":{"type":"ryukyoku"}}
            {"kind":"mjai_event","ts_ms":1600,"event":{"type":"end_kyoku"}}
            """ + "\n");
        Fresh(1, 1700);
        Fresh(2, 1800);
        if (replay) Add(3, 1);
        Assert.Null(await flow.PollAsync());
        Assert.False(flow.IsPending);
        Assert.NotEqual(first.Key, flow.ActiveKey);
        Assert.Equal("web-1/2/6", flow.ActiveKey?.DecisionId);
        Fresh(3, 1900);
        if (replay)
        {
            // A dropped duplicate leaves a sequence gap. Matcher conservatively closes this window.
            Assert.Null(await flow.PollAsync());
            Assert.False(flow.IsPending);
            Assert.Equal(1, peer.Turns);
            return;
        }
        Assert.Equal("web-1/2/6", (await Result()).Key.DecisionId);
        Assert.Equal(2, peer.Turns);
    }

    [Fact]
    public async Task TruncateAndRecover()
    {
        Open();
        Add(0, 12);
        Add(13, 1);
        Assert.Equal(AdviceSource.Cloud, (await Result()).Source);
        File.WriteAllText(path, "");
        Assert.Null(await flow.PollAsync());
        Assert.Equal(SyncStatus.Desynchronized, flow.Sync);
        Add(0, 2);
        Fresh(2, 2100);
        Fresh(3, 2200);
        var second = await Result();
        Assert.Equal("web-2/1/2", second.Key.DecisionId);
        Assert.Equal(AdviceSource.Cloud, second.Source);
        Assert.Equal(2, peer.Turns);
    }

    [Fact]
    public async Task CancelPoll()
    {
        await Hold();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => flow.PollAsync(new(true)).AsTask());
        Assert.Null(flow.ActiveKey);
        Assert.Equal(SyncStatus.Desynchronized, flow.Sync);
        await peer.Stopped.Task.WaitAsync(Limit);
    }
}
