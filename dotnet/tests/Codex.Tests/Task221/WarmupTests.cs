using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Codex.Tests.Task221;

public class WarmupTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);
    private static readonly string Input = Fixtures.Load()["domain.legacy"].Input.GetRawText();
    private static Request Sample(int n = 8) =>
        Request.FromFixture(Input.Replace("sample/1/8", $"sample/1/{n}"));

    private static async Task Failure(string code, Task operation)
    {
        var error = await Assert.ThrowsAsync<CodexFailure>(() => operation.WaitAsync(Limit));
        Assert.Equal(code, error.Code);
        Assert.Null(error.InnerException);
    }

    [Fact]
    public async Task OnlyConnectionIsReused()
    {
        var peer = new Simulation();
        int starts = 0, deadlines = 0;
        using var client = new DecisionClient(() => { starts++; return peer; }, peer.Clock, peer.Timer,
            _ => { deadlines++; return Limit; });
        Assert.Equal(0, starts);
        await client.WarmupAsync(Limit);
        await client.WarmupAsync(Limit);
        Assert.Equal(["initialize", "initialized", "config/read", "account/read", "account/rateLimits/read",
            "model/list", "account/read", "account/rateLimits/read"], peer.Methods.ToArray());
        Assert.Equal(0, deadlines);
        Assert.False(client.TurnSent);
        Assert.Null(client.FirstMessage);
        await client.AskAsync(Sample(), default);
        Assert.Equal("t1", peer.Turn.GetProperty("threadId").GetString());
        peer.Answer = ClientTests.Answer.Replace("sample/1/8", "sample/1/9");
        await client.AskAsync(Sample(9), default);
        Assert.Equal("t2", peer.Turn.GetProperty("threadId").GetString());
        Assert.Equal(1, starts);
        Assert.Equal(2, deadlines);
        Assert.Equal(["account/read", "account/rateLimits/read", "thread/start", "mcpServerStatus/list",
            "turn/start", "account/read", "account/rateLimits/read", "thread/unsubscribe", "thread/start",
            "mcpServerStatus/list", "turn/start"], peer.Methods.Skip(8).ToArray());
    }

    [Fact]
    public async Task IndependentSessions()
    {
        var a = new Simulation();
        var b = new Simulation();
        using var first = a.Client();
        using var second = b.Client();
        await first.WarmupAsync(Limit);
        Assert.Empty(b.Methods);
        await first.AskAsync(Sample(), default);
        first.Dispose();
        Assert.True(a.Closed);
        await second.AskAsync(Sample(), default);
        Assert.False(b.Closed);
        Assert.Equal("initialize", b.Methods.First());
        await Failure("cancelled", first.WarmupAsync(Limit).AsTask());
    }

    [Theory]
    [InlineData("bad", "invalid_rpc")]
    [InlineData("mcp", "mcp_enabled")]
    [InlineData("api", "requires_chatgpt_pro")]
    [InlineData("unknown", "unknown_quota")]
    [InlineData("exhausted", "quota_exhausted")]
    [InlineData("hidden", "model_unavailable")]
    public async Task FailedWarmupDropsConnection(string mode, string code)
    {
        var bad = new Simulation { Mode = mode };
        var next = new Simulation();
        var peers = new Queue<Simulation>([bad, next]);
        using var client = new DecisionClient(peers.Dequeue, next.Clock, next.Timer, _ => Limit);
        await Failure(code, client.WarmupAsync(Limit).AsTask());
        Assert.True(bad.Closed);
        Assert.DoesNotContain("thread/start", bad.Methods);
        Assert.DoesNotContain("turn/start", bad.Methods);
        Assert.Empty(next.Methods);
        await client.AskAsync(Sample(), default);
        Assert.Equal("initialize", next.Methods.First());
    }

    [Theory]
    [InlineData("unknown", "unknown_quota", false)]
    [InlineData("unsafe", "unsafe_thread", false)]
    [InlineData("cursor", "mcp_enabled", false)]
    [InlineData("io", "transport_error", true)]
    [InlineData("disconnect", "disconnected", true)]
    [InlineData("pending", "timeout", true)]
    [InlineData("pending", "cancelled", true)]
    public async Task RecoverOnlyOnNewDecision(string mode, string code, bool sent)
    {
        var a = new Simulation();
        var b = new Simulation { Answer = ClientTests.Answer.Replace("sample/1/8", "sample/1/9") };
        var peers = new Queue<Simulation>([a, b]);
        using var client = new DecisionClient(peers.Dequeue, a.Clock, a.Timer, _ => Limit);
        await client.WarmupAsync(Limit);
        a.Mode = mode;
        using var cancel = new CancellationTokenSource();
        var pending = client.AskAsync(Sample(), cancel.Token).AsTask();
        if (code == "timeout") a.Timer.Fire();
        if (code == "cancelled") cancel.Cancel();
        await Failure(code, pending);
        Assert.Equal(sent, client.TurnSent);
        Assert.True(a.Closed);
        await Failure("duplicate_or_stale", client.AskAsync(Sample(), default).AsTask());
        Assert.Single(peers);
        Assert.Equal(sent ? 1 : 0, a.Methods.Count(m => m == "turn/start"));
        Assert.Equal("sample/1/9", (await client.AskAsync(Sample(9), default)).DecisionId);
        Assert.Equal("initialize", b.Methods.First());
        Assert.Single(b.Methods, m => m == "turn/start");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BusyRejectsBothWithoutTouchingOwner(bool warming)
    {
        var peer = new Simulation { Mode = warming ? "read" : "pending" };
        using var client = peer.Client();
        using var cancel = new CancellationTokenSource();
        Task pending = warming ? client.WarmupAsync(Limit, cancel.Token).AsTask()
            : client.AskAsync(Sample(), cancel.Token).AsTask();
        Assert.False(pending.IsCompleted);
        await Failure("busy", client.WarmupAsync(Limit).AsTask());
        await Failure("busy", client.AskAsync(Sample(9), default).AsTask());
        Assert.Equal(!warming, client.TurnSent);
        Assert.False(peer.Closed);
        cancel.Cancel();
        await Failure("cancelled", pending);
        Assert.True(peer.Closed);
    }

    [Fact]
    public async Task AbsoluteDeadlineAndPreflight()
    {
        var peer = new Simulation { Mode = "write" };
        using var client = peer.Client();
        peer.Clock.AdvanceBy(TimeSpan.FromSeconds(4));
        await Failure("timeout", client.WarmupAsync(peer.Clock.Now).AsTask());
        await Failure("cancelled", client.WarmupAsync(Limit, new CancellationToken(true)).AsTask());
        Assert.Empty(peer.Methods);
        var pending = client.WarmupAsync(Limit).AsTask();
        Assert.Equal(TimeSpan.FromSeconds(1), peer.Timer.Due);
        peer.Timer.Fire();
        await Failure("timeout", pending);
        Assert.True(peer.Closed);
        Assert.False(client.TurnSent);
    }

    [Fact]
    public async Task FailedRecheckPreservesLedger()
    {
        var first = new Simulation();
        var next = new Simulation();
        var peers = new Queue<Simulation>([first, next]);
        using var client = new DecisionClient(peers.Dequeue, first.Clock, first.Timer, _ => Limit);
        await client.AskAsync(Sample(), default);
        first.Mode = "unknown";
        await Failure("unknown_quota", client.WarmupAsync(Limit).AsTask());
        Assert.True(first.Closed);
        Assert.False(client.TurnSent);
        Assert.Null(client.FirstMessage);
        await client.WarmupAsync(Limit);
        await Failure("duplicate_or_stale", client.AskAsync(Sample(), default).AsTask());
        Assert.DoesNotContain("turn/start", next.Methods);
        Assert.Single(first.Methods, m => m == "turn/start");
    }

    [Fact]
    public async Task WarmupAtDeadlineDoesNotPublishReadyPeer()
    {
        var peer = new Simulation();
        using var client = new DecisionClient(() => new TimedPeer(peer), peer.Clock, peer.Timer, _ => Limit);
        await Failure("timeout", client.WarmupAsync(TimeSpan.FromMilliseconds(4456)).AsTask());
        Assert.Equal("model/list", peer.Methods.Last());
        Assert.True(peer.Closed);
        Assert.False(client.TurnSent);
    }

    // TASK-104 virtual milliseconds. The external reference wait precedes AskAsync.
    private sealed class TimedPeer(Simulation peer) : ISimulatedTransport
    {
        public void Dispose() => peer.Dispose();
        public Task<string?> ReadAsync(CancellationToken token) => peer.ReadAsync(token);
        public Task WriteAsync(string line, CancellationToken token)
        {
            var result = peer.WriteAsync(line, token);
            int ms = peer.Methods.Last() switch
            {
                "initialize" => 150, "config/read" => 50, "account/read" => 3906,
                "account/rateLimits/read" => 300, "model/list" => 50,
                "thread/start" => 30, "turn/start" => 100, _ => 0
            };
            peer.Clock.AdvanceBy(TimeSpan.FromMilliseconds(ms));
            return result;
        }
    }

    [Theory]
    [InlineData(false, 4500, 20, "account/rateLimits/read")]
    [InlineData(true, 4500, 20, null)]
    [InlineData(true, 4500, 64, "turn/start")]
    [InlineData(false, 3500, 20, "account/read")]
    [InlineData(true, 3500, 20, "account/read")]
    public async Task Window(bool warm, int budget, int verify, string? failedStage)
    {
        var peer = new Simulation();
        peer.Complete = () => peer.Clock.AdvanceBy(TimeSpan.FromMilliseconds(verify));
        TimeSpan end = default;
        using var client = new DecisionClient(() => new TimedPeer(peer), peer.Clock, peer.Timer, _ => end);
        if (warm)
        {
            await client.WarmupAsync(Limit);
            Assert.Equal(TimeSpan.FromMilliseconds(4456), client.Elapsed);
        }
        var start = peer.Clock.Now;
        end = start + TimeSpan.FromMilliseconds(budget);
        peer.Clock.AdvanceBy(TimeSpan.FromMilliseconds(100));
        var result = client.AskAsync(Sample(), default).AsTask();
        Assert.Equal(TimeSpan.FromMilliseconds(budget - 100), peer.Timer.Due);
        if (failedStage == null)
        {
            await result;
            Assert.Equal(TimeSpan.FromMilliseconds(4456), peer.Clock.Now - start);
        }
        else
        {
            await Failure("timeout", result);
            Assert.Equal(failedStage, peer.Methods.Last());
            Assert.True(peer.Closed);
            Assert.Equal(failedStage == "turn/start", client.TurnSent);
        }
    }
}
