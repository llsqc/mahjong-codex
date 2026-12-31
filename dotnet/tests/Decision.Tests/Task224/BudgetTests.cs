using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Decision.Tests;

public sealed partial class DecisionTests
{
    [Theory]
    [InlineData("east_only", 6000, 4299, 4300, "cloud")]
    [InlineData("hanchan", 6000, 4300, 4300, "timeout")]
    [InlineData("east_only", 6000, 4301, 4300, "timeout")]
    [InlineData("east_only", 6000, 4500, 4300, "expired")]
    [InlineData("hanchan", 6000, 5000, 4300, "expired")]
    [InlineData("east_only", 5000, 3499, 3500, "cloud")]
    [InlineData("hanchan", 5000, 3500, 3500, "timeout")]
    [InlineData("east_only", 3000, 1500, 1500, "timeout")]
    [InlineData("hanchan", 3000, 1499, 1500, "cloud")]
    public async Task Task224SharedDeadline(string format, int game, int reply, int limit, string code)
    {
        var turn = Turns("state." + format)[0];
        var clock = new ManualClock(Start);
        var budget = new ResponseBudget(turn, new(Draw, Start, Start + Ms(game)));
        Assert.Equal(Start + Ms(Math.Min(game, 5000)), budget.Deadline);
        clock.AdvanceBy(Ms(100)); // reader
        clock.AdvanceBy(Ms(200)); // reference
        Assert.Equal(Ms(limit - 300), budget.Remaining(clock));
        clock.AdvanceBy(Ms(400)); // simulated warmup
        var client = new Client((r, _) =>
        {
            clock.AdvanceTo(Start + Ms(reply));
            return new(Reply(r, "a0"));
        });
        using var app = new Scheduler(Session, clock, new Timers(), client);
        var result = await app.DecideBudgetedAsync(budget, [Ref(turn)]);
        Assert.Equal(code, result.Reason);
        Assert.Equal(Start + Ms(limit), Scheduler.DeadlineFor(Assert.Single(client.Requests)));
        if (code == "expired") Assert.Null(result.Advice);
        else
        {
            Assert.Equal(Ms(reply), result.Advice!.Elapsed);
            Assert.Equal(code == "cloud" ? AdviceSource.Cloud : AdviceSource.Akagi, result.Advice.Source);
            Assert.Same(turn.Legal!.Actions[code == "cloud" ? 0 : 1], result.Advice.Action);
        }
        Assert.Null((await app.DecideBudgetedAsync(budget, [Ref(turn)])).Advice);
        Assert.Single(client.Requests);
    }

    [Theory]
    [InlineData("missing_reference")]
    [InlineData("ambiguous_reference")]
    [InlineData("invalid_reference")]
    [InlineData("no_legal_choice")]
    [InlineData("late_reference")]
    [InlineData("expired")]
    [InlineData("cancelled")]
    public async Task Task224NoRequest(string code)
    {
        var t = Turns()[0];
        if (code == "no_legal_choice")
            t = new(Session, t.Sequence, t.Sync, t.Live, t.State, t.Prefix, true, t.Key!.DecisionId,
                new([], true, []), t.Deadline);
        var budget = new ResponseBudget(t, new(Draw, Start));
        var clock = new ManualClock(code switch
        {
            "late_reference" => budget.Cutoff,
            "expired" => budget.Deadline,
            _ => Start
        });
        BoundReference[] candidates = code switch
        {
            "missing_reference" => [],
            "ambiguous_reference" => [Ref(t), Ref(t, "a0")],
            "invalid_reference" => [Ref(t, "unknown")],
            _ => [Ref(t)]
        };
        var client = new Client((r, _) => new(Reply(r)));
        using var app = new Scheduler(Session, clock, new Timers(), client);
        var result = await app.DecideBudgetedAsync(budget, candidates, new(code == "cancelled"));
        Assert.Null(result.Advice);
        Assert.Equal(code, result.Reason);
        Assert.Null((await app.DecideBudgetedAsync(budget, [Ref(t)])).Advice);
        Assert.Empty(client.Requests);
    }

    [Theory]
    [InlineData(2999)]
    [InlineData(2100)]
    public async Task Task224ShortTime(int game)
    {
        var t = Turns()[0];
        var clock = new ManualClock(Start + Ms(200));
        var budget = new ResponseBudget(t, new(Draw, Start, Start + Ms(game)));
        var client = new Client((r, _) => new(Reply(r)));
        using var app = new Scheduler(Session, clock, new Timers(), client);
        var result = await app.DecideBudgetedAsync(budget, [Ref(t)]);
        Assert.Empty(client.Requests);
        Assert.Equal("short_time", result.Reason);
        Assert.Equal(AdviceSource.Akagi, result.Advice!.Source);
        Assert.Same(t.Legal!.Actions[1], result.Advice.Action);
        Assert.True(budget.CanPresent(t.Key, clock, default));
        Assert.False(budget.CanPresent(Turns()[1].Key, clock, default));
        Assert.False(budget.CanPresent(t.Key, clock, new(true)));
        clock.AdvanceTo(budget.Deadline);
        Assert.False(budget.CanPresent(t.Key, clock, default));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Task224StalledWarmup(bool cancel)
    {
        var t = Turns()[0];
        var clock = new ManualClock(Start + Ms(1800));
        var timers = new Timers();
        var pending = new TaskCompletionSource<Answer>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken signal = default;
        using var stop = new CancellationTokenSource();
        var client = new Client((r, token) =>
        {
            signal = token;
            timers.Watch = true;
            return new(pending.Task);
        });
        using var app = new Scheduler(Session, clock, timers, client);
        var budget = new ResponseBudget(t, new(Draw, Start, t.Deadline));
        var waiting = app.DecideBudgetedAsync(budget, [Ref(t)], stop.Token).AsTask();
        var timer = await timers.Armed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(Ms(1700), timer.Due);
        Assert.Null((await app.DecideBudgetedAsync(budget, [Ref(t)])).Advice);
        Assert.False(signal.IsCancellationRequested);
        clock.AdvanceBy(timer.Due);
        if (cancel) stop.Cancel();
        timer.Fire();
        var result = await waiting.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(signal.IsCancellationRequested);
        Assert.Equal(cancel ? "cancelled" : "timeout", result.Reason);
        if (cancel) Assert.Null(result.Advice);
        else Assert.Equal(AdviceSource.Akagi, result.Advice!.Source);
        pending.SetResult(Reply(Assert.Single(client.Requests)));
        Assert.Null((await app.DecideBudgetedAsync(budget, [Ref(t)])).Advice);
        Assert.Single(client.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Task224SafeFallback(bool malformed)
    {
        var t = Turns()[0];
        var clock = new ManualClock(Start);
        var budget = new ResponseBudget(t, new(Draw, Start));
        var client = new Client((r, _) => malformed ? new(Reply(r, "unknown")) :
            throw new IOException("private-value"));
        using var app = new Scheduler(Session, clock, new Timers(), client);
        var result = await app.DecideBudgetedAsync(budget, [Ref(t)]);
        Assert.Single(client.Requests);
        Assert.Equal(malformed ? "invalid" : "unavailable", result.Reason);
        Assert.Equal(AdviceSource.Akagi, result.Advice!.Source);
        Assert.Same(t.Legal!.Actions[1], result.Advice.Action);
        Assert.DoesNotContain("private-value", result.Advice.Reason);
    }

    [Fact]
    public void Task224PresentationBoundary()
    {
        var t = Turns()[0];
        var budget = new ResponseBudget(t, new(Draw, Start));
        var clock = new ManualClock(Start + Ms(4300));
        Assert.Equal(TimeSpan.Zero, budget.Remaining(clock));
        clock.AdvanceBy(Ms(200));
        Assert.True(budget.CanPresent(t.Key, clock, default));
        clock.AdvanceBy(TimeSpan.FromTicks(1));
        Assert.False(budget.CanPresent(t.Key, clock, default));
    }

    private sealed class BudgetSearch(ManualClock clock, bool late) : ISearch
    {
        public TimeSpan Limit { get; private set; }
        public System.Collections.Immutable.ImmutableArray<Candidate> Rank(TableSnapshot turn,
            TimeSpan deadline, CancellationToken token)
        {
            Limit = deadline;
            if (late) clock.AdvanceTo(deadline);
            return [.. turn.Legal!.Actions.Select(a => new Candidate(a,
                System.Collections.Immutable.ImmutableDictionary<string, Fact>.Empty))];
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Task224OfflineRanking(bool late)
    {
        var t = Turns()[0];
        var clock = new ManualClock(Start + Ms(1250));
        var budget = new ResponseBudget(t, new(Draw, Start, Start + Ms(4000)));
        var search = new BudgetSearch(clock, late);
        using var app = new Scheduler(Session, clock, new Timers(), search: search);
        var result = await app.DecideBudgetedAsync(budget, [Ref(t)]);
        Assert.Equal(Start + Ms(2500), search.Limit);
        Assert.Equal(late ? "timeout" : "offline", result.Reason);
        if (late) Assert.Null(result.Advice);
        else
        {
            Assert.Equal(AdviceSource.Offline, result.Advice!.Source);
            Assert.Null(result.Advice.Reference);
            Assert.Contains(result.Advice.Action, t.Legal!.Actions);
        }
    }

    [Theory]
    [InlineData(4499, "cloud")]
    [InlineData(4500, "timeout")]
    public async Task Task224LegacyCutoff(int reply, string code)
    {
        var t = Turns()[0];
        var clock = new ManualClock(Start);
        var client = new Client((r, _) =>
        {
            clock.AdvanceBy(Ms(reply));
            return new(Reply(r));
        });
        using var app = new Scheduler(Session, clock, new Timers(), client);
        var advice = await app.DecideAsync(t, Ref(t), CancellationToken.None);
        Assert.Equal(Start + Ms(4500), Scheduler.DeadlineFor(Assert.Single(client.Requests)));
        Assert.NotNull(advice);
        Assert.Equal(code, advice.FallbackReason ?? advice.Source.ToString().ToLowerInvariant());
    }
}
