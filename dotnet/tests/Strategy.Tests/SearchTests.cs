using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using MahjongCodex.Tiles;
using Xunit;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Strategy.Tests;

public class SearchTests
{
    private static readonly TimeSpan End = TimeSpan.FromSeconds(5);
    private static readonly JsonElement Oracle = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "../../../../../../tests/TASK-088/synthetic.json")));
    private static JsonElement Sample(string name) => Oracle.GetProperty("cases").EnumerateArray()
        .Single(c => c.GetProperty("name").GetString() == name);

    private static TableSnapshot Turn(string name = "ties", bool reverse = false, long generation = 1,
        string id = "m/h/1", bool live = true, bool complete = true)
    {
        var sample = Sample(name);
        var actions = sample.GetProperty("actions").EnumerateArray().Select(a => Action.FromJson(a.GetRawText()));
        var events = sample.GetProperty("events").EnumerateArray().Select(e => Event.FromJson(e.GetRawText()));
        return new(new(TableSourceKind.AkagiLog, generation), 1, SyncStatus.Synchronized, live,
            State.FromJson(sample.GetProperty("state").GetRawText()), events, true, id,
            new([.. reverse ? actions.Reverse() : actions], complete, []), End);
    }

    private static object[] Encode(Shape s) => [s.Discard, s.Shanten, s.Improvements.Select(t =>
        new object[] { t.Base, t.Unseen, t.Codes.Select(c => new object?[] { c.Code, c.Count }) })];

    private static JsonElement Encode(SearchResult r) => JsonSerializer.SerializeToElement(new object[]
    {
        r.Status, r.Probes, r.Horizon, r.Projections.Select(p => new object[]
        {
            p.ActionId, Encode(p.Current), p.Branches.Select(b => new object[] { b.Draw, b.AfterDraw, b.Choices.Select(Encode) })
        })
    });

    [Theory]
    [InlineData("ties")]
    [InlineData("walls")]
    [InlineData("open")]
    [InlineData("partial")]
    [InlineData("locked")]
    [InlineData("free")]
    [InlineData("fixed")]
    public void PythonOracle(string name)
    {
        var sample = Sample(name);
        var turn = Turn(name);
        ISearch port = new Search(new ManualClock(), sample.GetProperty("budget").GetInt32(),
            reds: sample.GetProperty("reds").Deserialize<int[]>());
        var search = (Search)port;
        var cold = search.Analyze(turn, End);
        ParityAssert.Equal(name, sample.GetProperty("search"), Encode(cold));
        var warm = search.Analyze(turn, End);
        Assert.Equal(name != "partial", warm.CacheHit);
        if (warm.CacheHit) Assert.Equal(0, warm.Probes);
        ParityAssert.Equal(name, Encode(cold), Encode(warm with { Probes = cold.Probes }));
        var facts = Defense.Facts(turn.State!, turn.Legal!.Actions, turn.Prefix);
        ParityAssert.Equal(name, sample.GetProperty("facts"),
            JsonSerializer.SerializeToElement(facts.ToDictionary(x => x.Key, x => x.Value.Json)));
        var ranked = port.Rank(turn, End, default);
        if (name == "partial")
        {
            Assert.Empty(ranked);
            Assert.Single(cold.Projections);
            return;
        }
        ParityAssert.Equal(name, sample.GetProperty("order"), JsonSerializer.SerializeToElement(ranked.Select(c => c.Action.Id)));
        foreach (var c in ranked)
        {
            Assert.Equal(10, c.Facts.Count);
            Assert.All(c.Facts.Values, fact => Assert.Equal(c.Action.Id, fact.ActionId));
            Assert.Equal("exact", c.Facts["ukeire." + c.Action.Id].Precision);
        }
        var noCache = new Search(new ManualClock(), capacity: 0, reds: sample.GetProperty("reds").Deserialize<int[]>());
        Assert.Equal(ranked.Select(c => c.Action.Id), noCache.Rank(turn, End, default).Select(c => c.Action.Id));
    }

    [Fact]
    public void StableTiesFollowCallerEvenOnCacheHit()
    {
        var search = new Search(new ManualClock());
        search.Analyze(Turn(), End);
        var turn = Turn(reverse: true, id: "m/h/2");
        Assert.True(search.Analyze(turn, End).CacheHit);
        Assert.Equal(["d", "r", "q", "a", "z"], search.Rank(turn, End, default).Select(c => c.Action.Id));
        Assert.False(search.Analyze(Turn(generation: 2), End).CacheHit);
        Assert.Empty(search.Rank(Turn(live: false), End, default));
        Assert.Empty(search.Rank(Turn(complete: false), End, default));
    }

    [Fact]
    public void TimeoutAndCancellationRetainOnlyFinishedPrefixes()
    {
        var clock = new ManualClock();
        var search = new Search(clock);
        using var stop = new CancellationTokenSource();
        var turn = Turn();
        var cancelled = search.Analyze(turn, End, stop.Token, _ => stop.Cancel());
        Assert.Equal("cancelled", cancelled.Status);
        Assert.Single(cancelled.Projections);
        Assert.Throws<OperationCanceledException>(() => search.Rank(turn, End, stop.Token));
        var timed = search.Analyze(turn, End, progress: _ => clock.AdvanceTo(End));
        Assert.Equal("timeout", timed.Status);
        Assert.Single(timed.Projections);
        Assert.Empty(search.Rank(turn, End + End, default));
        Assert.Equal("budget", new Search(new ManualClock(), 0).Analyze(turn, End).Status);
    }

    [Fact]
    public void NoFalsePassFromIncompleteWindow()
    {
        var turn = Turn();
        var state = turn.State!;
        var pass = Event.FromJson("""{"match_id":"m","hand_id":"h","seq":2,"actor":3,"kind":"pass","payload":{}}""");
        Assert.False(Defense.Opponents(state, [.. turn.Prefix.Take(2), pass])[0].Genbutsu("5p"));
        Assert.True(Defense.Opponents(state, turn.Prefix)[0].Genbutsu("5p"));
        Assert.Equal("river_mismatch", Assert.Throws<ContractException>(() =>
            Defense.Opponents(state, turn.Prefix.Take(1))).Code);
        Assert.Equal("red_quota_conflict", Assert.Throws<ContractException>(() =>
            new Search(new ManualClock(), reds: [0, 0, 0]).Analyze(turn, End)).Code);
    }

    [Fact]
    public void AllSingleWinScenariosWithTiedScores()
    {
        var rules = new WinRules(30000, 4, "negative", true, true, true, true, [2, 1, 3, 0]);
        var state = Turn().State!;
        var rows = Placement.Scenarios(state, rules, [8000, 240, 1000, 240]);
        ParityAssert.Equal("placements", Oracle.GetProperty("placements"), JsonSerializer.SerializeToElement(
            rows.Select(row => new { row.Winner, row.Discarder, Results = row.Results.Select(r =>
                new { r.Basic, r.Deltas, r.Before, r.After, r.Transition }) }),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower }));
        Assert.Equal(16, Placement.Scenarios(state, rules).Length);
        var win = Action.FromJson("""{"id":"t","kind":"tsumo","target":0}""");
        var score = new Score(1, 30, 0, rows[0].Results[0].Deltas);
        Assert.Equal(1, Placement.Settle(state, rules, win, score, 240, 2000).Gain);
        Assert.Throws<ContractException>(() => Placement.Settle(state, rules, win, score, 240, 0));
        Assert.Equal(240, rows[0].Minimum(3)!.Basic);
    }

    private sealed class SyntheticRules : IRules
    {
        public List<string> Seen { get; } = [];
        public LegalActions Enumerate(State state, ActionWindow window, ImmutableArray<Event> prefix)
        {
            if (state.Draw == null) return new([Action.FromJson("""{"kind":"pass","id":"p"}""")], true, []);
            Seen.Add(state.Draw.Code);
            var id = window.Buttons.Contains("rebind") ? "changed" : "d";
            var discard = Action.FromJson(JsonSerializer.Serialize(new
                { id, kind = "discard", tile = state.Draw.Code, tsumogiri = true }));
            return new([discard], true, []);
        }

        public Score? Evaluate(State state, Action win, ImmutableArray<Event> prefix) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData("ukeire.called_once")]
    [InlineData("ukeire.red_quota")]
    public async Task PrecomputeRechecksActualActionAndVersion(string id)
    {
        var sample = Fixtures.Load()[id];
        var state = State.FromJson(sample.Input.GetProperty("state").GetRawText());
        var rules = new SyntheticRules();
        var clock = new ManualClock();
        await using var cache = new DrawCache(rules, clock);
        var reaction = new ActionWindow("discard", 1, new("1m"), ["pass"]);
        using var stop = new CancellationTokenSource();
        Assert.True(await cache.Start(1, state, [], End, stop.Token, [1, 1, 1], reaction));
        ParityAssert.Equal(id, sample.Expected.GetProperty("draws"), JsonSerializer.SerializeToElement(rules.Seen));
        Assert.NotNull(cache.Lookup(1, state, reaction with { Buttons = ["pass"] }));
        Assert.Null(cache.Lookup(1, state, reaction with { Target = 2 }));
        var data = JsonNode.Parse(state.ToJson())!;
        data["hand"]!.AsArray().Add("0p");
        data["draw"] = "0p";
        var window = new ActionWindow("draw", null, null, []);
        Assert.Null(cache.Lookup(1, State.FromJson(data.ToJsonString()), window));
        data["remaining"] = 68;
        var actual = State.FromJson(data.ToJsonString());
        var entry = Assert.IsType<DrawAnalysis>(cache.Lookup(1, actual, window));
        Assert.Single(entry.Ukeire);
        Assert.Equal(9, entry.Facts.Count);
        Assert.Null(cache.Lookup(1, actual, window with { Buttons = ["rebind"] }));
        await Assert.ThrowsAsync<ContractException>(() => cache.Start(1, state, [], End));
        stop.Cancel();
        Assert.Null(cache.Lookup(1, actual, window));
        Assert.False(await cache.Start(2, state, [], TimeSpan.Zero));
        Assert.Null(cache.Lookup(1, actual, window));
    }

    [Fact]
    public async Task WorkerRejectsStaleVersionsAndReusesOnlyCompletedSearch()
    {
        await using var pool = new SearchPool(new ManualClock());
        async Task<SearchResult> Finish(long version)
        {
            for (int i = 0; i < 10000; i++)
            {
                if (pool.Poll(version)?.Result is { Status: not "running" } result) return result;
                await Task.Delay(1);
            }
            throw new TimeoutException();
        }
        pool.Submit(1, Turn("free"), End);
        pool.Submit(2, Turn(), End);
        Assert.Null(pool.Poll(1));
        Assert.Throws<ContractException>(() => pool.Submit(2, Turn(), End));
        Assert.Equal("complete", (await Finish(2)).Status);
        pool.Submit(3, Turn(reverse: true), End);
        Assert.True((await Finish(3)).CacheHit);
        pool.Submit(4, Turn(), TimeSpan.Zero);
        Assert.Equal("timeout", (await Finish(4)).Status);
        Assert.False(pool.Cancel(3));
        await pool.DisposeAsync();
        Assert.Null(pool.Poll(4));
        Assert.Throws<ObjectDisposedException>(() => pool.Submit(5, Turn(), End));
    }

    [Fact]
    public void MixedActionsKeepSlotsAndHandChangeClearsCache()
    {
        var search = new Search(new ManualClock());
        var turn = Turn();
        var pass = Action.FromJson("""{"id":"pass","kind":"pass"}""");
        var mixed = new TableSnapshot(turn.Session, 2, SyncStatus.Synchronized, true, turn.State, turn.Prefix, true,
            "m/h/2", new(turn.Legal!.Actions.Insert(1, pass), true, []), End);
        var ranked = search.Rank(mixed, End, default);
        Assert.Equal(["d", "pass", "r", "z", "a", "q"], ranked.Select(c => c.Action.Id));
        Assert.Empty(ranked[1].Facts);
        var next = new TableSnapshot(turn.Session, 3, SyncStatus.Synchronized, true, turn.State, [], false,
            "m/next/1", mixed.Legal, End);
        Assert.False(search.Analyze(next, End).CacheHit);
        Assert.False(search.Analyze(mixed, End).CacheHit);
    }

    [Fact]
    public void BudgetExactBoundaryAndWarmDeadline()
    {
        var turn = Turn();
        var clock = new ManualClock();
        var search = new Search(clock, 175);
        Assert.Equal("complete", search.Analyze(turn, End).Status);
        Assert.Equal(4, new Search(clock, 174).Analyze(turn, End).Projections.Length);
        clock.AdvanceTo(End);
        Assert.Equal("timeout", search.Analyze(turn, End).Status);
        Assert.Empty(search.Rank(turn, End + End, default));
    }
}
