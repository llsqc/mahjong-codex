using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using Xunit;
using Move = MahjongCodex.Domain.Action;

namespace MahjongCodex.Parity.Tests;

public class ParityTests
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();

    [Fact]
    public void FixtureIntegrityAndNormalizationAreRepeatable()
    {
        Assert.Equal(53, Cases.Count);
        Assert.Equal(12, Cases.Values.Select(c => c.Module).Distinct().Count());
        foreach (var (id, sample) in Fixtures.Load())
        {
            var normalized = ParityAssert.Normalize(sample.Expected);
            Assert.Equal(normalized, ParityAssert.Normalize(JsonElement.Parse(normalized)));
            Cases[id].AssertExpected(JsonElement.Parse(normalized));
        }
    }

    [Theory]
    [InlineData("domain.legacy")]
    [InlineData("domain.unknown")]
    [InlineData("domain.bad_id")]
    public void ReplayDomainContract(string id)
    {
        var sample = Cases[id];
        try
        {
            var request = Request.FromFixture(sample.Input.GetRawText());
            var answer = Answer.FromJson(sample.Input.GetProperty("answer").GetRawText());
            request.ValidateAnswer(answer);
            sample.AssertExpected(JsonSerializer.SerializeToElement(new { request = request.Json, answer = answer.Json }));
        }
        catch (ContractException ex)
        {
            sample.AssertExpected(JsonSerializer.SerializeToElement(new { error = ex.Code }));
        }
    }

    [Theory]
    [InlineData("sources.pon_east_only")]
    [InlineData("sources.pon_hanchan")]
    public void SameTurnComparesStructuredInputAndBothExportedWindows(string id)
    {
        var sample = Cases[id];
        var steam = sample.Input.GetProperty("SteamVision");
        var vision = steam.GetProperty("state");
        var log = sample.Input.GetProperty("AkagiLog");
        var rows = log.GetProperty("rows");
        var start = rows[1].GetProperty("data").GetProperty("event");
        var call = rows[rows.GetArrayLength() - 1].GetProperty("data").GetProperty("event");
        Assert.Equal("after_call", steam.GetProperty("window").GetProperty("phase").GetString());
        Assert.Equal("pon", call.GetProperty("type").GetString());
        Assert.Equal("P", call.GetProperty("pai").GetString());
        var self = vision.GetProperty("self").GetInt32();
        Assert.Equal(self, call.GetProperty("actor").GetInt32());
        var meld = vision.GetProperty("melds")[self][0];
        Assert.Equal("pon", meld.GetProperty("kind").GetString());
        Assert.Equal("5z", meld.GetProperty("tile").GetString());
        ParityAssert.Equal(id, call.GetProperty("target"), meld.GetProperty("target"));
        ParityAssert.Equal(id, start.GetProperty("scores"), vision.GetProperty("scores"));
        ParityAssert.Equal(id, start.GetProperty("bakaze"), vision.GetProperty("round_wind"));
        ParityAssert.Equal(id, log.GetProperty("match_format"), vision.GetProperty("match_format"));
        Assert.Contains(start.GetProperty("tehais")[self].EnumerateArray(), t => t.GetString() == "5mr");
        Assert.Contains(vision.GetProperty("hand").EnumerateArray(), t => t.GetString() == "0m");
        var logWindow = sample.Expected.GetProperty("AkagiLog");
        var visionWindow = sample.Expected.GetProperty("SteamVision");
        ParityAssert.Equal(id, logWindow, visionWindow);
        var state = State.FromJson(vision.GetRawText());
        ParityAssert.Equal(id, logWindow.GetProperty("state"), state.Json);
        var actions = logWindow.GetProperty("actions").EnumerateArray()
            .Select(a => Move.FromJson(a.GetRawText())).ToArray();
        Assert.Equal(11, actions.Length);
        foreach (var action in actions) state.ValidateAction(action);
        ParityAssert.Equal(id, visionWindow, JsonSerializer.SerializeToElement(
            new { state = state.Json, actions = actions.Select(a => a.Json) }));
    }

    [Fact]
    public void MutationPathsUseCaseIdAndFirstDifferentIndex()
    {
        Mutate("actions.calls_red", "$.actions[0].consumed[0]", n => n["actions"]![0]!["consumed"]![0] = "5m");
        Mutate("score.ron_red_east_only", "$.deltas[1]", n =>
        {
            n["deltas"]![1] = 4400;
            n["deltas"]![3] = -4400;
        });
        Mutate("sources.pon_hanchan", "$.SteamVision.actions[0].id", n =>
        {
            var actions = n["SteamVision"]!["actions"]!.AsArray();
            var first = actions[0];
            actions.RemoveAt(0);
            actions.Insert(1, first);
        });
        Mutate("sources.pon_east_only", "$.SteamVision.state.hand[3]", n =>
            n["SteamVision"]!["state"]!["hand"]![3] = "5m");
        Mutate("sources.pon_hanchan", "$.AkagiLog.state.melds[1][0].target", n =>
            n["AkagiLog"]!["state"]!["melds"]![1]![0]!["target"] = 2);
        Mutate("domain.legacy", "$.request.deadline_ms", n => n["request"]!["deadline_ms"] = 5000);
        Mutate("domain.bad_id", "$.error", n => n["error"] = "other");
    }

    private static void Mutate(string id, string path, Action<JsonNode> edit)
    {
        var sample = Cases[id];
        var copy = JsonNode.Parse(sample.Expected.GetRawText())!;
        edit(copy);
        var actual = JsonSerializer.SerializeToElement(copy);
        var error = Assert.Throws<ParityException>(() => sample.AssertExpected(actual));
        Assert.Equal(id, error.CaseId);
        Assert.Equal(path, error.Difference.Path);
        Assert.NotEqual(error.Difference.Expected, error.Difference.Actual);
        Assert.Equal(error.Difference, ParityAssert.FirstDifference(sample.Expected, actual));
    }

    [Theory]
    [InlineData("""{"x":null}""", "{}", "$.x", "null", "<missing>")]
    [InlineData("[]", "[null]", "$[0]", "<missing>", "null")]
    [InlineData("[1,1]", "[1]", "$[1]", "1", "<missing>")]
    [InlineData("""{"z":0,"a.b":false}""", """{"z":1,"a.b":0}""", "$[\"a.b\"]", "false", "0")]
    [InlineData("9007199254740993", "9007199254740992", "$", "9007199254740993", "9007199254740992")]
    [InlineData("1e-500", "0", "$", "1e-500", "0")]
    [InlineData("1", "\"1\"", "$", "1", "\"1\"")]
    public void StrictDifferences(string expected, string actual, string path, string left, string right) =>
        Assert.Equal(new Difference(path, left, right),
            ParityAssert.FirstDifference(JsonElement.Parse(expected), JsonElement.Parse(actual)));

    [Fact]
    public void OnlySortObjectsAndExplicitSets()
    {
        var a = JsonElement.Parse("""{"b":[2,1,1],"a":0.1250,"c":-0}""");
        var b = JsonElement.Parse("""{"a":125e-3,"c":0,"b":[2,1,1]}""");
        Assert.Equal(ParityAssert.Normalize(a), ParityAssert.Normalize(b));
        Assert.Equal(new[] { 2, 10 }, ParityAssert.SortedSetValues(new HashSet<int> { 10, 2 }));
        Assert.Equal(new[] { "Z", "a" }, ParityAssert.SortedSetValues(new HashSet<string> { "a", "Z" }));
    }

    [Fact]
    public void DuplicateFieldsCannotHideInEqualInput()
    {
        var invalid = JsonElement.Parse("""[{"id":1,"\u0069d":1}]""");
        var error = Assert.Throws<JsonException>(() => ParityAssert.Equal("duplicate", invalid, invalid));
        Assert.Contains("$[0].id", error.Message);
        Assert.Throws<JsonException>(() => ParityAssert.Normalize(default));
    }

    [Fact]
    public void RequestRejectsLocalAndUnknownFields()
    {
        var expected = Cases["domain.legacy"].Expected.GetProperty("request");
        foreach (var name in new[] { "deadline_ms", "answer", "unknown" })
        {
            var copy = JsonNode.Parse(expected.GetRawText())!;
            copy[name] = null;
            var invalid = copy.ToJsonString();
            Assert.Equal("fields", Assert.Throws<ContractException>(() => Request.FromJson(invalid)).Code);
            Assert.Equal(new Difference("$." + name, "<missing>", "null"),
                ParityAssert.FirstDifference(expected, JsonElement.Parse(invalid)));
        }
    }

    [Fact]
    public void ClockAllowsTiesAndRejectsRewind()
    {
        var clock = new ManualClock(TimeSpan.FromSeconds(10));
        IClock observed = clock;
        clock.AdvanceTo(TimeSpan.FromSeconds(10));
        clock.AdvanceBy(TimeSpan.FromMilliseconds(125));
        Assert.Equal(TimeSpan.FromMilliseconds(10125), observed.Now);
        clock.AdvanceTo(TimeSpan.FromSeconds(15));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.AdvanceBy(TimeSpan.FromTicks(-1)));
        Assert.Equal(TimeSpan.FromSeconds(15), observed.Now);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManualClock(TimeSpan.FromTicks(-1)));
    }
}
