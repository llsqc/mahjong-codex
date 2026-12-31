using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Decision.Tests;

public sealed partial class DecisionTests
{
    // Timer callbacks only run when the test advances the shared monotonic timeline.
    private sealed class Timers : TimeProvider
    {
        internal readonly TaskCompletionSource<(TimeSpan Due, System.Action Fire)> Armed =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool Watch;
        private sealed class Handle : ITimer
        {
            public bool Change(TimeSpan due, TimeSpan period) => throw new NotSupportedException();
            public void Dispose() { }
            public ValueTask DisposeAsync() => default;
        }
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan due, TimeSpan period)
        {
            if (Watch) Armed.TrySetResult((due, () => callback(state)));
            return new Handle();
        }
    }

    [Fact]
    public async Task ShortWindowReturnsBeforeTransportAndRetiresOnCancel()
    {
        var turn = Turns()[0];
        var late = new TaskCompletionSource<Answer>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken signal = default;
        var client = new Client((request, token) =>
        {
            signal = token;
            return new(late.Task);
        });
        using var app = new Scheduler(Session, new ManualClock(Start), new Timers(), client);
        var advice = await app.DecideAsync(turn, Ref(turn), new Opportunity(Draw, Start, Start + Ms(2100)))
            .AsTask().WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal("short_time", advice!.FallbackReason);
        Assert.False(signal.IsCancellationRequested);
        app.Cancel();
        Assert.True(signal.IsCancellationRequested);
        late.SetResult(Reply(Assert.Single(client.Requests), "a0"));
        Assert.Null(await app.DecideAsync(turn, Ref(turn), CancellationToken.None));
    }

    [Fact]
    public async Task StalledTransportStopsAtAbsoluteCutoff()
    {
        var turn = Turns()[0];
        var clock = new ManualClock(Start + Ms(1800));
        var timers = new Timers();
        var late = new TaskCompletionSource<Answer>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken signal = default;
        var client = new Client((request, token) =>
        {
            signal = token;
            timers.Watch = true;
            return new(late.Task);
        });
        using var app = new Scheduler(Session, clock, timers, client);
        var waiting = app.DecideAsync(turn, Ref(turn), CancellationToken.None).AsTask();
        var timer = await timers.Armed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(Ms(2700), timer.Due);
        clock.AdvanceBy(timer.Due);
        timer.Fire();
        var advice = await waiting.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.True(signal.IsCancellationRequested);
        Assert.Equal("timeout", advice!.FallbackReason);
        Assert.Equal(Ms(4500), advice.Elapsed);
        late.SetResult(Reply(Assert.Single(client.Requests), "a0"));
        Assert.Equal("a1", advice.Action.Id);
        Assert.Null(await app.DecideAsync(turn, Ref(turn), CancellationToken.None));
    }
}
