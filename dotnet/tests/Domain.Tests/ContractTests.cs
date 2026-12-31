using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace MahjongCodex.Domain.Tests;

internal static class Samples
{
    private static readonly string Root = Path.GetFullPath("../../../../../..", AppContext.BaseDirectory);
    internal static string Example => File.ReadAllText(Path.Combine(Root, "contracts", "example.json"));
    internal static JsonObject Fixture() => JsonNode.Parse(Example)!.AsObject();

    internal static JsonElement[] Cases(string module)
    {
        var dir = Path.Combine(Root, "migration", "fixtures");
        var manifest = JsonElement.Parse(File.ReadAllBytes(Path.Combine(dir, "manifest.json")));
        var ids = new HashSet<string>();
        var selected = new List<JsonElement>();
        foreach (var entry in manifest.GetProperty("modules").EnumerateArray())
        {
            var name = entry.GetProperty("module").GetString();
            var file = entry.GetProperty("file").GetString()!;
            Assert.Equal(name + ".json", file);
            Assert.Equal(Path.GetFileName(file), file);
            byte[] bytes = File.ReadAllBytes(Path.Combine(dir, file));
            Assert.Equal(entry.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(bytes)));
            var rows = JsonElement.Parse(bytes);
            Assert.Equal(entry.GetProperty("count").GetInt32(), rows.GetArrayLength());
            foreach (var row in rows.EnumerateArray())
            {
                Assert.True(ids.Add(row.GetProperty("id").GetString()!));
                Assert.Equal(name, row.GetProperty("module").GetString());
                Assert.True(JsonElement.DeepEquals(manifest.GetProperty("baseline"), row.GetProperty("baseline")));
                if (name == module) selected.Add(row);
            }
        }
        Assert.Equal(manifest.GetProperty("count").GetInt32(), ids.Count);
        Assert.NotEmpty(selected);
        return selected.ToArray();
    }
}

public sealed class ContractTests
{
    [Xunit.Fact]
    public void HistoricalFixtureSeparatesAnswerAndLocalFields()
    {
        var input = Samples.Fixture();
        var answer = Answer.FromJson(input["answer"]!.ToJsonString());
        input["deadline_ms"] = 5000;
        var request = Request.FromFixture(input.ToJsonString());
        request.ValidateAnswer(answer);
        Assert.Throws<ContractException>(() => Request.FromJson(input.ToJsonString()));
        input.Remove("deadline_ms");
        input.Remove("answer");
        Assert.True(JsonNode.DeepEquals(input, JsonNode.Parse(request.ToJson())));
        Assert.Null(request.Facts["f1"].Precision);
        Assert.Null(request.State.Remaining);
        Assert.Equal(JsonValueKind.Null, request.State.Json.GetProperty("remaining").ValueKind);
        Assert.True(JsonElement.DeepEquals(request.Json, Request.FromJson(request.ToJson()).Json));
    }

    [Xunit.Fact]
    public void ManifestDomainCases()
    {
        var rows = Samples.Cases("domain");
        Assert.Equal(3, rows.Length);
        foreach (var row in rows)
        {
            var input = row.GetProperty("input");
            var expected = row.GetProperty("expected");
            if (expected.TryGetProperty("error", out var error))
            {
                Assert.Equal(error.GetString(), Assert.Throws<ContractException>(() =>
                    Request.FromFixture(input.GetRawText())).Code);
                continue;
            }
            var req = Request.FromFixture(input.GetRawText());
            var ans = Answer.FromJson(input.GetProperty("answer").GetRawText());
            req.ValidateAnswer(ans);
            Assert.True(JsonElement.DeepEquals(expected.GetProperty("request"), JsonElement.Parse(req.ToJson())));
            Assert.True(JsonElement.DeepEquals(expected.GetProperty("answer"), JsonElement.Parse(ans.ToJson())));
        }
    }

    private static void CheckActions(JsonElement stateJson, JsonElement actions)
    {
        var state = State.FromJson(stateJson.GetRawText());
        Assert.True(JsonElement.DeepEquals(stateJson, JsonElement.Parse(state.ToJson())));
        foreach (var a in actions.EnumerateArray())
        {
            var action = Action.FromJson(a.GetRawText());
            state.ValidateAction(action);
            Assert.True(JsonElement.DeepEquals(a, JsonElement.Parse(action.ToJson())));
        }
    }

    [Xunit.Fact]
    public void BothSourcesPreserveRedTilesCallsAndActionOrder()
    {
        var cases = Samples.Cases("sources");
        Assert.Equal(2, cases.Length);
        foreach (var row in cases)
        {
            var expected = row.GetProperty("expected");
            var web = expected.GetProperty("AkagiLog");
            var vision = expected.GetProperty("SteamVision");
            foreach (var result in new[] { web, vision })
                CheckActions(result.GetProperty("state"), result.GetProperty("actions"));
            Assert.True(JsonElement.DeepEquals(web.GetProperty("actions"), vision.GetProperty("actions")));
        }
    }

    [Xunit.Fact]
    public void CandidateShapesFromBaseline()
    {
        foreach (var row in Samples.Cases("actions"))
            CheckActions(row.GetProperty("input").GetProperty("state"), row.GetProperty("expected").GetProperty("actions"));
    }

    [Theory]
    [InlineData("decision_id", "\"a/b/１\"")]
    [InlineData("decision_id", "\"a/ /1\"")]
    [InlineData("decision_id", "null")]
    [InlineData("schema_version", "1.0")]
    [InlineData("mode", "\"offline\"")]
    [InlineData("state.match_format", "\"south\"")]
    [InlineData("state.match_format", "null")]
    [InlineData("state.draw", "\"0z\"")]
    [InlineData("state.dealer", "4")]
    [InlineData("state.self", "null")]
    [InlineData("state.round_number", "0")]
    [InlineData("state.riichi", "[null,1,true,false]")]
    [InlineData("state.remaining", "71")]
    [InlineData("state.scores", "[1,2,3]")]
    [InlineData("state.dora_indicators", "[\"0m\",\"5m\",\"0m\",\"5m\"]")]
    [InlineData("state.discards", "[[{\"tile\":\"9s\",\"called_by\":1}],[],[],[]]")]
    [InlineData("actions", "[]")]
    [InlineData("actions", "null")]
    [InlineData("akagi.decision_id", "\"m/h/3\"")]
    [InlineData("akagi.ranked", "[\"b\",\"a\"]")]
    [InlineData("akagi.ranked", "[\"a\",\"a\"]")]
    [InlineData("akagi.ranked", "[\"a\",\"unknown\"]")]
    [InlineData("akagi.probabilities", "{\"a\":0.8,\"b\":0.7}")]
    [InlineData("akagi.probabilities", "{\"c\":0.5}")]
    [InlineData("facts.f1", "null")]
    [InlineData("facts.f1", "{\"text\":\"x\",\"precision\":\"exact\",\"actor\":0,\"action_id\":\"x\"}")]
    [InlineData("state.path", "\"mock\"")]
    [InlineData("session", "1")]
    [InlineData("source", "\"AkagiLog\"")]
    public void RejectsInvalidInput(string path, string value)
    {
        var input = Samples.Fixture();
        var keys = path.Split('.');
        JsonNode node = input;
        foreach (var key in keys.SkipLast(1)) node = node[key]!;
        node[keys[^1]] = JsonNode.Parse(value);
        Assert.Throws<ContractException>(() => Request.FromFixture(input.ToJsonString()));
    }

    [Theory]
    [InlineData("decision_id", "other/1/8")]
    [InlineData("action_id", "x")]
    [InlineData("fact_ids", "x")]
    [InlineData("reason", " ")]
    public void RejectsInvalidAnswer(string key, string value)
    {
        var answer = Samples.Fixture()["answer"]!;
        answer[key] = key == "fact_ids" ? new JsonArray(value) : JsonValue.Create(value);
        var req = Request.FromFixture(Samples.Example);
        Assert.Throws<ContractException>(() => req.ValidateAnswer(Answer.FromJson(answer.ToJsonString())));
    }

    [Xunit.Fact]
    public void LegacyDefaultsPartialRankingAndNullableExtensions()
    {
        var fixture = Samples.Fixture();
        fixture.Remove("play_style");
        fixture["state"]!.AsObject().Remove("remaining");
        fixture["state"]!["riichi"] = new JsonArray(null, false, true, null);
        fixture["state"]!["history_complete"] = null;
        fixture["state"]!["scores"]![1] = null;
        fixture["akagi"]!["ranked"] = new JsonArray("a");
        fixture["facts"]!["f1"] = JsonNode.Parse("""{"text":"x","actor":null,"action_id":"a","precision":"estimate"}""");
        var req = Request.FromFixture(fixture.ToJsonString());
        Assert.Equal("balanced", req.PlayStyle);
        Assert.Equal("estimate", req.Facts["f1"].Precision);
        Assert.False(req.State.Json.TryGetProperty("remaining", out _));
        Assert.Null(req.State.Scores[1]);
        var legal = Samples.Fixture()["actions"]!.AsArray().Select(a => Action.FromJson(a!.ToJsonString())).ToArray();
        req.ValidateComplete(legal);
        Assert.Throws<ContractException>(() => req.ValidateComplete(legal, true));
        Assert.Throws<ContractException>(() => req.ValidateComplete(legal.Take(1)));
        fixture["play_style"] = "future";
        Assert.Equal("balanced", Request.FromFixture(fixture.ToJsonString()).PlayStyle);
    }

    [Xunit.Fact]
    public void RejectsDuplicateKeysAndActions()
    {
        Assert.Throws<ContractException>(() => Action.FromJson("""{"id":"a","id":"b","kind":"pass"}"""));
        var fixture = Samples.Fixture();
        var actions = fixture["actions"]!;
        actions[1]!["id"] = "a";
        Assert.Equal("duplicate_action_id", Assert.Throws<ContractException>(() =>
            Request.FromFixture(fixture.ToJsonString())).Code);
        actions[1] = actions[0]!.DeepClone();
        actions[1]!["id"] = "b";
        Assert.Equal("action_set", Assert.Throws<ContractException>(() =>
            Request.FromFixture(fixture.ToJsonString())).Code);
    }

    [Xunit.Fact]
    public void TypedBuilderAndSerializerUseOnlyV1Fields()
    {
        var req = Request.FromFixture(Samples.Example);
        var built = Request.Create(req.DecisionId, req.State, req.Actions, req.Facts, req.Akagi);
        var wire = JsonSerializer.Serialize(built);
        Assert.True(JsonElement.DeepEquals(req.Json, JsonElement.Parse(wire)));
        Assert.True(JsonElement.DeepEquals(req.Json, JsonSerializer.Deserialize<Request>(wire)!.Json));
        Assert.Throws<ContractException>(() => JsonSerializer.Deserialize<Request>(Samples.Example));
    }

    [Xunit.Fact]
    public void NonDecisionPrefixRequiresKnownSeat()
    {
        var session = new TableSession(TableSourceKind.AkagiLog, 1);
        var e = Event.FromJson("""{"match_id":"m","hand_id":"h","actor":2,"seq":3,"kind":"draw","payload":{"tile":"0p"}}""");
        TableSnapshot Snapshot(int? seat) => new(session, 3, SyncStatus.Synchronized, true, prefix: [e], selfSeat: seat);
        Assert.Throws<ContractException>(() => Snapshot(null));
        Assert.Throws<ContractException>(() => Snapshot(0));
        Assert.Null(Snapshot(2).Key);
        Assert.Single(Snapshot(2).Prefix);
    }

    [Xunit.Fact]
    public void StateAndEventWireShapesFromBothFormats()
    {
        foreach (var row in Samples.Cases("state"))
        {
            var events = new List<Event>();
            foreach (var step in row.GetProperty("expected").EnumerateArray())
            {
                if (step.TryGetProperty("event", out var e) && e.ValueKind != JsonValueKind.Null)
                    events.Add(Event.FromJson(e.GetRawText()));
                if (step.TryGetProperty("state", out var state) && state.ValueKind != JsonValueKind.Null)
                    CheckActions(state, step.GetProperty("legal").GetProperty("actions"));
            }
            Assert.Equal(events.Count, Event.Prefix(events, 0).Length);
        }
    }

    [Xunit.Fact]
    public void MatchReferenceWireShapes()
    {
        foreach (var row in Samples.Cases("match"))
        foreach (var step in row.GetProperty("expected").EnumerateArray())
        {
            var reference = step.GetProperty("reference");
            if (reference.ValueKind == JsonValueKind.Null) continue;
            var parsed = Reference.FromJson(reference.GetRawText());
            Assert.Equal(step.GetProperty("decision_id").GetString(), parsed.DecisionId);
            Assert.True(JsonElement.DeepEquals(reference, parsed.Json));
        }
    }

    [Xunit.Fact]
    public void ScoreInputsPreserveWinTargets()
    {
        foreach (var row in Samples.Cases("score"))
        {
            var input = row.GetProperty("input");
            State.FromJson(input.GetProperty("state").GetRawText())
                .ValidateAction(Action.FromJson(input.GetProperty("action").GetRawText()));
        }
    }
}
