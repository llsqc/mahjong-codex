using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using MahjongCodex.Scoring;
using Xunit;

namespace MahjongCodex.GameState.Tests;

public class ParityTests
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    private static Tracker Create(JsonElement input) => new(new(TableSourceKind.AkagiLog, 1),
        input.GetProperty("match_id").GetString()!, input.GetProperty("match_format").GetString()!);
    private static IEnumerable<WebRow> Rows(JsonElement input) =>
        input.GetProperty("rows").EnumerateArray().Select(r => new WebRow(RowKind.MjaiEvent,
            r.GetProperty("epoch").GetInt64(), r.GetProperty("seq").GetInt64(),
            TimeSpan.FromSeconds(r.GetProperty("seen").GetDouble()), r.GetProperty("live").GetBoolean(),
            r.GetProperty("data")));

    [Theory]
    [InlineData("state.east_only")]
    [InlineData("state.hanchan")]
    [InlineData("state.wrong_actor")]
    public void EveryRow(string id)
    {
        var fixture = Cases[id];
        var tracker = Create(fixture.Input);
        List<object> trace = [];
        foreach (var row in Rows(fixture.Input))
        {
            try
            {
                var turn = tracker.Feed(row);
                var inspection = turn.Key == null ? null :
                    new Rules().Inspect(turn.State!, tracker.Context!.Window, tracker.Context!.Passed, null);
                if (turn.Key != null)
                {
                    Assert.Equal(row.Seen + TimeSpan.FromSeconds(5), turn.Deadline);
                    Assert.True(turn.PrefixComplete);
                }
                trace.Add(new
                {
                    source_seq = tracker.Prefix?.SourceSeq, @event = turn.Prefix.LastOrDefault()?.Json,
                    decision_id = turn.Key?.DecisionId, state = turn.Key == null ? (JsonElement?)null : turn.State!.Json,
                    legal = turn.Legal == null ? null : new
                    {
                        actions = turn.Legal.Actions.Select(a => a.Json), complete = turn.Legal.Complete,
                        reasons = turn.Legal.Reasons, passed = inspection!.Passed.ToString().ToLowerInvariant(),
                        waits = inspection.Waits, river_furiten = inspection.RiverFuriten
                    }
                });
            }
            catch (ContractException ex) { trace.Add(new { error = ex.Code }); }
        }
        fixture.AssertExpected(JsonSerializer.SerializeToElement(trace));
    }

    [Theory]
    [InlineData("sources.pon_east_only")]
    [InlineData("sources.pon_hanchan")]
    public void BothSources(string id)
    {
        var fixture = Cases[id];
        var input = fixture.Input.GetProperty("AkagiLog");
        var tracker = Create(input);
        var web = Rows(input).Select(tracker.Feed).ToArray()[^1];
        var observation = fixture.Input.GetProperty("SteamVision");
        var window = observation.GetProperty("window");
        var vision = Snapshots.Observe(new(TableSourceKind.SteamVision, 2), 1, true,
            State.FromJson(observation.GetProperty("state").GetRawText()), web.Key!.DecisionId,
            new(window.GetProperty("phase").GetString()!, null, null, []), web.Deadline, new Rules());
        Assert.False(vision.PrefixComplete);
        Assert.NotEqual(web.Key, vision.Key);
        static object Pair(TableSnapshot turn) => new
        {
            state = turn.State!.Json, actions = turn.Legal!.Actions.Select(a => a.Json)
        };
        fixture.AssertExpected(JsonSerializer.SerializeToElement(new { AkagiLog = Pair(web), SteamVision = Pair(vision) }));
    }
}
