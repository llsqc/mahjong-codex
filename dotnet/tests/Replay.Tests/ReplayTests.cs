using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Replay.Tests;

public class ReplayTests
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    private static readonly TableSession Session = new(TableSourceKind.AkagiLog, 1);
    private readonly ManualClock clock = new(TimeSpan.FromSeconds(10));
    private readonly Diagnostics log = new(90);

    private static WebRow[] Rows(string id = "state.east_only") =>
        Cases[id].Input.GetProperty("rows").EnumerateArray().Select(r => new WebRow(RowKind.MjaiEvent,
            r.GetProperty("epoch").GetInt64(), r.GetProperty("seq").GetInt64(),
            TimeSpan.FromSeconds(r.GetProperty("seen").GetDouble()), r.GetProperty("live").GetBoolean(),
            r.GetProperty("data"))).ToArray();

    private Simulation Source(IEnumerable<WebRow> rows, string format = "east_only", string match = "synthetic") =>
        new(rows, Session, match, format, clock);

    private sealed class Stub(Func<TableSnapshot, Advice?> respond) : IDecision
    {
        public ValueTask<Advice?> DecideAsync(TableSnapshot turn, BoundReference? reference, CancellationToken token)
            => ValueTask.FromResult(respond(turn));
    }

    private static Advice First(TableSnapshot turn) =>
        new(turn.Key!, turn.Legal!.Actions[0], AdviceSource.Offline, "private_text", TimeSpan.Zero);

    private async Task<List<Advice>> Run(ITableSource source, IDecision? decision = null,
        CancellationToken token = default, Func<TableSnapshot, BoundReference?>? reference = null)
    {
        IReplay replay = new OfflineReplay(clock, decision ?? new SeededDecision(90), log, reference);
        List<Advice> results = [];
        await foreach (var value in replay.RunAsync(source, token)) results.Add(value);
        return results;
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task OrderedWindows(string format)
    {
        var id = "state." + format;
        var fixture = Cases[id];
        int count = 0;
        await foreach (var turn in Source(Rows(id), format).ReadAsync(default))
        {
            var expected = fixture.Expected[count++];
            ParityAssert.Equal(id, expected.GetProperty("decision_id"), JsonSerializer.SerializeToElement(turn.Key?.DecisionId));
            ParityAssert.Equal(id, expected.GetProperty("event"), JsonSerializer.SerializeToElement(turn.Prefix.LastOrDefault()?.Json));
            if (turn.Key == null) continue;
            ParityAssert.Equal(id, expected.GetProperty("state"), turn.State!.Json);
            ParityAssert.Equal(id, expected.GetProperty("legal").GetProperty("actions"),
                JsonSerializer.SerializeToElement(turn.Legal!.Actions.Select(a => a.Json)));
        }
        Assert.Equal(fixture.Expected.GetArrayLength(), count);
    }

    [Fact]
    public async Task FutureAndHiddenDrawAreIsolated()
    {
        var rows = Rows();
        var original = await Run(Source(rows));
        rows[4] = rows[4] with { Data = JsonDocument.Parse(rows[4].Data.GetRawText().Replace("\"?\"", "\"9s\"")).RootElement };
        var other = new ReplayTests();
        var changed = await other.Run(other.Source(rows));
        Assert.Equal(original.Select(a => a.Action.Id), changed.Select(a => a.Action.Id));
        await foreach (var turn in Source(rows).ReadAsync(default))
            Assert.All(turn.Prefix.Where(e => e.Actor != 0), e => Assert.Null(e.Draw));

        IEnumerable<WebRow> Prefix()
        {
            foreach (var row in rows.Take(3)) yield return row;
            throw new InvalidOperationException("future");
        }
        var replay = new OfflineReplay(clock, new SeededDecision(90), new Diagnostics(90));
        await using var it = replay.RunAsync(Source(Prefix()), default).GetAsyncEnumerator();
        Assert.True(await it.MoveNextAsync());
        Assert.Equal(original[0].Action.ToJson(), it.Current.Action.ToJson());
    }

    [Fact]
    public async Task WrongActorIsCountedOutsideDecisionDenominator()
    {
        var error = await Assert.ThrowsAsync<ContractException>(() => Run(Source(Rows("state.wrong_actor"))));
        Assert.Equal("replay_source", error.Code);
        Assert.Equal(1, log.Report().SourceFailures);
        Assert.Empty(log.Report().Turns);
    }

    [Fact]
    public async Task GapPreservesPriorEvidence()
    {
        var rows = Rows();
        await Assert.ThrowsAsync<ContractException>(() => Run(Source([.. rows.Take(3), rows[4]])));
        Assert.Single(log.Report().Turns);
        Assert.Equal(1, log.Report().SourceFailures);
    }

    [Fact]
    public async Task HistoryAndDuplicatesDoNotTrigger()
    {
        var rows = Rows();
        rows[2] = rows[2] with { Live = false };
        Assert.Single(await Run(Source(rows)));
        Assert.Empty(await Run(Source(rows)));
        Assert.Equal(1, log.Report().Duplicates);
        Assert.Single(log.Report().Turns);
    }

    [Theory]
    [InlineData("null", Outcome.NoAnswer)]
    [InlineData("late", Outcome.Timeout)]
    [InlineData("throw", Outcome.Error)]
    [InlineData("cancel", Outcome.Cancelled)]
    [InlineData("timeout", Outcome.Timeout)]
    [InlineData("wrong", Outcome.Stale)]
    [InlineData("illegal", Outcome.Invalid)]
    [InlineData("reason", Outcome.Invalid)]
    public async Task FailedFirstWindowRetained(string fault, Outcome expected)
    {
        var results = await Run(Source(Rows(), match: @"C:\private_user"), new Stub(t =>
        {
            if (t.Sequence != 3) return First(t);
            if (fault == "late") clock.AdvanceBy(TimeSpan.FromSeconds(5));
            return fault switch
            {
                "null" => null,
                "throw" => throw new InvalidOperationException(@"C:\private_user\raw.log"),
                "cancel" => throw new OperationCanceledException(),
                "timeout" => throw new TimeoutException(),
                "wrong" => First(t) with { Key = new(new(TableSourceKind.AkagiLog, 2), t.Key!.DecisionId) },
                "illegal" => First(t) with { Action = Domain.Action.FromJson(
                    """{"id":"a0","kind":"discard","tile":"1s","tsumogiri":false}""") },
                "reason" => First(t) with { Reason = " " },
                _ => First(t)
            };
        }));
        var report = log.Report();
        Assert.Equal(expected, report.Turns[0].Outcome);
        Assert.Equal(fault == "late" ? Outcome.Timeout : Outcome.Delivered, report.Turns[1].Outcome);
        Assert.Null(report.Turns[0].Delivered);
        Assert.Equal(2, report.Overall.Opportunities);
        Assert.Equal(fault == "late" ? 2 : 1, report.Overall.Failed);
        Assert.Equal(2 - report.Overall.Failed, results.Count);
        var json = JsonSerializer.Serialize(report);
        foreach (var marker in new[] { "private", "raw.log", "mjai_event", "5pr", "synthetic" })
            Assert.DoesNotContain(marker, json);
    }

    [Fact]
    public async Task CancellationSealsInFlightWindow()
    {
        using var stop = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Run(Source(Rows()), new Stub(t => { stop.Cancel(); return First(t); }), stop.Token));
        Assert.Equal(Outcome.Cancelled, Assert.Single(log.Report().Turns).Outcome);
    }

    [Fact]
    public async Task ObservedPlayerAndReferenceAreIndependent()
    {
        BoundReference Ref(TableSnapshot t)
        {
            var id = t.Legal!.Actions[1].Id;
            return new(t.Key!, ReferenceSource.BotReaction, Reference.FromJson(JsonSerializer.Serialize(
                new { decision_id = t.Key!.DecisionId, action_id = id, ranked = new[] { id } })));
        }
        await Run(Source(Rows()), new Stub(t => t.Sequence == 3
            ? First(t) with { Source = AdviceSource.Cloud }
            : First(t) with { Source = AdviceSource.Akagi, Action = t.Legal!.Actions[1], FallbackReason = "timeout" }),
            reference: Ref);
        var report = log.Report();
        Assert.Equal(new Rate(0, 1), report.Overall.Agreement);
        Assert.Equal(new Rate(1, 1), report.Overall.Changed);
        Assert.Null(report.Turns[1].Played);
        Assert.Equal(new Rate(1, 2), report.Overall.CloudTimeout);
        Assert.Equal(new Rate(2, 2), report.Overall.Success);
    }

    [Fact]
    public async Task PercentilesRetainFailuresAndSeparateMisses()
    {
        for (int i = 1; i <= 20; i++)
        {
            await Run(Source(Rows().Take(3), match: $"match{i}"), new Stub(t =>
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(i));
                return i == 20 ? null : First(t);
            }));
        }
        log.Missed(new(Session, "miss/1/1"), "hanchan");
        var report = log.Report();
        Assert.Equal(new Latency(20, 10.5, 19), report.Overall.Timing[Segment.Decision]);
        Assert.Equal(new Rate(19, 21), report.Overall.Success);
        Assert.Equal(2, report.Overall.Failed);
        Assert.Equal(1, report.Overall.Counts[Outcome.Missed]);
        Assert.Null(report.Groups[1].Statistics.Timing[Segment.Total].P95Ms);
        Assert.Null(report.Overall.Agreement.Fraction);
    }

    [Theory]
    [InlineData("east_only", 15, "E")]
    [InlineData("hanchan", 27, "S")]
    public async Task WholeMatchRepeatsWithSameSeed(string format, int expected, string finalWind)
    {
        var rows = SyntheticMatch.Rows(format, clock);
        var results = await Run(Source(rows, format));
        var again = new ReplayTests();
        var second = await again.Run(again.Source(SyntheticMatch.Rows(format, again.clock), format));
        Assert.Equal(expected, results.Count);
        Assert.Equal(expected, results.Select(r => r.Key).Distinct().Count());
        Assert.Equal(expected, log.Report().Overall.Changed.Denominator);
        Assert.Equal(results.Select(r => r.Action.ToJson()), second.Select(r => r.Action.ToJson()));
        Assert.Equal(JsonSerializer.Serialize(log.Report()), JsonSerializer.Serialize(again.log.Report()));
        var openings = rows.Select(r => r.Data.GetProperty("event"))
            .Where(e => e.GetProperty("type").GetString() == "start_kyoku").ToArray();
        Assert.Equal(expected / 3, openings.Length);
        Assert.Equal(finalWind, openings[^1].GetProperty("bakaze").GetString());
        Assert.Equal(4, openings[^1].GetProperty("kyoku").GetInt32());
        Assert.Equal(1, openings[^1].GetProperty("honba").GetInt32());
    }

    [Fact]
    public async Task CrossSessionReferenceRejectedBeforeDecision()
    {
        int calls = 0;
        Assert.Empty(await Run(Source(Rows()), new Stub(t => { calls++; return First(t); }),
            reference: t => new(new(new(TableSourceKind.AkagiLog, 2), t.Key!.DecisionId),
                ReferenceSource.BotReaction, Reference.FromJson(JsonSerializer.Serialize(
                    new { decision_id = t.Key.DecisionId, action_id = "a0", ranked = new[] { "a0" } })))));
        Assert.Equal(0, calls);
        Assert.Equal(2, log.Report().Overall.Counts[Outcome.Invalid]);
    }

    [Fact]
    public async Task NoAnswerStillRecordsActualMoveAndRedactsId()
    {
        await Run(Source(Rows(), match: @"C:\private_user"), new Stub(_ => null));
        var report = log.Report();
        Assert.NotNull(report.Turns[0].Played);
        Assert.Null(report.Turns[0].Changed);
        Assert.Null(report.Turns[1].Played);
        Assert.DoesNotContain("private_user", JsonSerializer.Serialize(report));
    }

    [Fact]
    public async Task FutureTimestampCannotProduceNegativeTiming()
    {
        var row = Rows()[0] with { Seen = clock.Now + TimeSpan.FromSeconds(1) };
        await Assert.ThrowsAsync<ContractException>(() => Run(Source([row])));
        Assert.Equal(1, log.Report().SourceFailures);
        Assert.Empty(log.Report().Turns);
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task PonUsesRealPostCallActions(string format)
    {
        var sample = Cases["sources.pon_" + format];
        var input = sample.Input.GetProperty("AkagiLog");
        var rows = input.GetProperty("rows").EnumerateArray().Select(r => new WebRow(RowKind.MjaiEvent,
            r.GetProperty("epoch").GetInt64(), r.GetProperty("seq").GetInt64(),
            TimeSpan.FromSeconds(r.GetProperty("seen").GetDouble()), r.GetProperty("live").GetBoolean(),
            r.GetProperty("data")));
        var turns = new List<TableSnapshot>();
        await foreach (var turn in Source(rows, format).ReadAsync(default)) turns.Add(turn);
        var last = turns[^1];
        ParityAssert.Equal(sample.Id, sample.Expected.GetProperty("AkagiLog"), JsonSerializer.SerializeToElement(
            new { state = last.State!.Json, actions = last.Legal!.Actions.Select(a => a.Json) }));
    }
}
