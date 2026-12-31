using System.Diagnostics;
using MahjongCodex.Codex.Tests.Task220;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Codex.Tests.Task221;

// The 220 fixture compiles to a fixed output path. Serialize with other fixture users.
[CollectionDefinition("WarmupPipe", DisableParallelization = true)]
public class WarmupPipeCollection;

[Collection("WarmupPipe")]
public class WarmupPipeTests(PeerFixture fixture) : IClassFixture<PeerFixture>
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(6);

    [Theory]
    [InlineData("close")]
    [InlineData("timeout")]
    [InlineData("cancel")]
    public async Task AbortWarmupReapsChild(string mode)
    {
        await using var pipe = fixture.Open("stall");
        using var child = Process.GetProcessById(int.Parse((await pipe.ReadAsync(default).WaitAsync(Limit))!));
        var peer = new Simulation();
        int starts = 0;
        using var client = new DecisionClient(() => ++starts == 1 ? pipe : peer, peer.Clock, peer.Timer, _ => Limit);
        using var cancel = new CancellationTokenSource();
        var pending = client.WarmupAsync(Limit, cancel.Token).AsTask();
        Assert.False(pending.IsCompleted);
        if (mode == "close") client.Dispose();
        else if (mode == "timeout") peer.Timer.Fire();
        else cancel.Cancel();
        var error = await Assert.ThrowsAsync<CodexFailure>(() => pending.WaitAsync(Limit));
        Assert.Equal(mode == "timeout" ? "timeout" : "cancelled", error.Code);
        Assert.False(client.TurnSent);
        await child.WaitForExitAsync().WaitAsync(Limit);
        await pipe.DisposeAsync().AsTask().WaitAsync(Limit);
        Assert.True(child.HasExited);
        if (mode == "close")
        {
            client.Dispose();
            await Assert.ThrowsAsync<CodexFailure>(() => client.WarmupAsync(Limit).AsTask());
            Assert.Equal(1, starts);
        }
        else
        {
            await client.WarmupAsync(Limit);
            Assert.Equal(2, starts);
            Assert.DoesNotContain("turn/start", peer.Methods);
        }
    }

    [Fact]
    public async Task PeerExitsDuringRecheck()
    {
        // The 220 single-turn script exits on a second account/read instead of thread/start.
        await using var pipe = fixture.Open("rpc");
        var peer = new Simulation();
        int starts = 0;
        using var client = new DecisionClient(() => ++starts == 1 ? pipe : peer, peer.Clock, TimeProvider.System, _ => Limit);
        await client.WarmupAsync(Limit);
        Assert.False(client.TurnSent);
        var error = await Assert.ThrowsAsync<CodexFailure>(() => client.WarmupAsync(Limit).AsTask());
        Assert.Equal("disconnected", error.Code);
        Assert.Equal(1, starts);
        await pipe.DisposeAsync().AsTask().WaitAsync(Limit);
        var request = Request.FromFixture(Fixtures.Load()["domain.legacy"].Input.GetRawText());
        await client.AskAsync(request, default);
        Assert.Equal(2, starts);
        Assert.Single(peer.Methods, m => m == "turn/start");
    }
}
