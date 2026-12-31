using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Codex.Tests;

public class ClientTests
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    internal static string Answer => Cases["domain.legacy"].Expected.GetProperty("answer").GetRawText();
    private static Request Sample(string n = "8") =>
        Request.FromFixture(Cases["domain.legacy"].Input.GetRawText().Replace("sample/1/8", "sample/1/" + n));

    [Theory]
    [InlineData("domain.legacy")]
    [InlineData("domain.unknown")]
    public async Task WireAndEarlyEvents(string id)
    {
        var sample = Cases[id];
        var req = Request.FromFixture(sample.Input.GetRawText());
        var peer = new Simulation();
        using var client = peer.Client(true);
        ICodexClient port = client;
        var answer = await port.AskAsync(req, default);
        var wire = peer.Turn.GetProperty("input")[0].GetProperty("text").GetString()!;
        sample.AssertExpected(JsonSerializer.SerializeToElement(new { request = JsonElement.Parse(wire), answer = answer.Json }));
        var schema = peer.Turn.GetProperty("outputSchema");
        Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
        var props = schema.GetProperty("properties");
        Assert.Equal(req.DecisionId, props.GetProperty("decision_id").GetProperty("enum")[0].GetString());
        Assert.Equal(["a", "b"], props.GetProperty("action_id").GetProperty("enum").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal("f1", props.GetProperty("fact_ids").GetProperty("items").GetProperty("enum")[0].GetString());
        Assert.True(client.TurnSent);
        Assert.Equal(TimeSpan.Zero, client.FirstMessage);
    }

    [Fact]
    public void InvalidInput()
    {
        var bad = Cases["domain.bad_id"];
        var ex = Assert.Throws<ContractException>(() => Request.FromFixture(bad.Input.GetRawText()));
        bad.AssertExpected(JsonSerializer.SerializeToElement(new { error = ex.Code }));
    }

    [Theory]
    [InlineData("sources.pon_east_only")]
    [InlineData("sources.pon_hanchan")]
    public async Task CompactRoundTrip(string id)
    {
        var source = Cases[id].Expected.GetProperty("SteamVision");
        var legal = source.GetProperty("actions").EnumerateArray().Select(a => Domain.Action.FromJson(a.GetRawText())).ToArray();
        var req = Request.FromJson(JsonSerializer.Serialize(new
        {
            schema_version = 1, decision_id = "sample/1/8", mode = "deep", state = source.GetProperty("state"),
            actions = source.GetProperty("actions"), facts = new { f1 = "合成", f2 = new { text = "保留赤牌", precision = "exact",
                actor = (int?)null, action_id = (string?)null } },
            akagi = new { decision_id = "sample/1/8", action_id = "a0", ranked = new[] { "a0" } }
        }));
        var wire = CompactRequest.Serialize(req, legal, true);
        Assert.StartsWith("{\"compact\":1,", wire);
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(wire) <
            System.Text.Encoding.UTF8.GetByteCount(CompactRequest.Serialize(req, legal)));
        ParityAssert.Equal(id, req.Json, CompactRequest.Verify(wire, req, legal).Json);
        foreach (string bad in new[] {
            wire.Replace("sample/1/8", "sample/2/1"), wire.Replace("保留赤牌", "替换事实"),
            wire.Replace("\"compact\":1", "\"compact\":1,\"compact\":1"),
            wire.Replace("\"state\":{", "\"state\":{\"future\":1,"),
            wire.Replace("\"a10\",", "\"a10\",null,") })
            Assert.Throws<ContractException>(() => CompactRequest.Verify(bad, req, legal));
        Assert.Throws<ContractException>(() => CompactRequest.Restore(wire.Replace("\"compact\":1", "\"compact\":2"), legal));
        Assert.Throws<ContractException>(() => CompactRequest.Restore(wire.Replace("\"tile\"", "\"id\""), legal));
        Assert.Throws<ContractException>(() => CompactRequest.Restore(wire, legal[..^1]));
        Assert.Throws<ContractException>(() => CompactRequest.Serialize(req, legal[..^1]));
        var peer = new Simulation { Answer = Answer.Replace("\"a\"", "\"a10\"") };
        using var client = peer.Client(true);
        Assert.Equal("a10", (await client.AskAsync(req, default)).ActionId);
        Assert.Equal(wire, peer.Turn.GetProperty("input")[0].GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RedCallsAndColumnOrder(bool mixed)
    {
        var sample = Cases["actions.calls_red"];
        var actions = sample.Expected.GetProperty("actions");
        var legal = actions.EnumerateArray().Select(a => Domain.Action.FromJson(a.GetRawText())).ToArray();
        var json = JsonSerializer.Serialize(new
        {
            schema_version = 1, decision_id = "calls/1/1", mode = "deep", state = sample.Input.GetProperty("state"),
            actions, facts = legal.ToDictionary(a => a.Id, a => new { text = "合成", precision = "exact", actor = 0, action_id = a.Id }),
            akagi = new { decision_id = "calls/1/1", action_id = "a0", ranked = new[] { "a0" } }
        });
        if (mixed) json = json.Replace("\"id\":\"a6\",\"kind\":\"pass\"", "\"kind\":\"pass\",\"id\":\"a6\"");
        var req = Request.FromJson(json);
        string wire = CompactRequest.Serialize(req, legal, true);
        Assert.Equal(!mixed, JsonElement.Parse(wire).TryGetProperty("compact", out _));
        var restored = CompactRequest.Verify(wire, req, legal);
        ParityAssert.Equal(sample.Id, actions, restored.Json.GetProperty("actions"));
    }

    [Theory]
    [InlineData("bad", "invalid_rpc", AdapterFailure.Invalid)]
    [InlineData("duplicate", "invalid_rpc", AdapterFailure.Invalid)]
    [InlineData("wrong_rpc", "disconnected")]
    [InlineData("reject", "rpc_rejected")]
    [InlineData("mcp", "mcp_enabled", AdapterFailure.Unsupported)]
    [InlineData("unsafe", "unsafe_thread", AdapterFailure.Unsupported)]
    [InlineData("cursor", "mcp_enabled", AdapterFailure.Unsupported)]
    [InlineData("hidden", "model_unavailable", AdapterFailure.Unsupported)]
    [InlineData("api", "requires_chatgpt_pro")]
    [InlineData("unknown", "unknown_quota")]
    [InlineData("bool", "unknown_quota")]
    [InlineData("exhausted", "quota_exhausted")]
    [InlineData("disconnect", "disconnected", AdapterFailure.Unavailable, true)]
    [InlineData("io", "transport_error", AdapterFailure.Unavailable, true)]
    [InlineData("limit", "quota_exhausted", AdapterFailure.Unavailable, true)]
    [InlineData("changed", "account_changed", AdapterFailure.Unavailable, true)]
    [InlineData("approval", "server_request_denied", AdapterFailure.Unavailable, true)]
    [InlineData("tool", "unexpected_item", AdapterFailure.Invalid, true)]
    [InlineData("reroute", "turn_failed", AdapterFailure.Unavailable, true)]
    [InlineData("failed", "turn_failed", AdapterFailure.Unavailable, true)]
    [InlineData("double", "invalid_answer", AdapterFailure.Invalid, true)]
    [InlineData("missing", "missing_answer", AdapterFailure.Invalid, true)]
    public async Task Reject(string mode, string code, AdapterFailure kind = AdapterFailure.Unavailable, bool sent = false)
    {
        var peer = new Simulation { Mode = mode };
        using var client = peer.Client();
        var failure = await Assert.ThrowsAsync<CodexFailure>(() => client.AskAsync(Sample(), default).AsTask());
        Assert.Equal((kind, code), (failure.Kind, failure.Code));
        Assert.DoesNotContain("PRIVATE", failure.ToString());
        Assert.True(peer.Closed);
        Assert.Equal(sent, client.TurnSent);
        Assert.Equal(sent ? 1 : 0, peer.Methods.Count(m => m == "turn/start"));
    }

    [Theory]
    [InlineData("sample/1/8", "sample/1/7")]
    [InlineData("\"a\"", "\"c\"")]
    [InlineData("f1", "f2")]
    [InlineData("{", "{\"action_id\":\"a\",")]
    [InlineData("{", "PRIVATE")]
    public async Task RejectInvalidAnswer(string before, string after)
    {
        var peer = new Simulation { Answer = Answer.Replace(before, after) };
        using var client = peer.Client();
        Assert.Equal("invalid_answer", (await Assert.ThrowsAsync<CodexFailure>(() =>
            client.AskAsync(Sample(), default).AsTask())).Code);
        Assert.True(peer.Closed);
    }

    [Theory]
    [InlineData("pending", true)]
    [InlineData("pending", false)]
    [InlineData("read", true)]
    [InlineData("write", true)]
    [InlineData("read", false)]
    [InlineData("write", false)]
    public async Task BlockedIO(string mode, bool cancel)
    {
        var peer = new Simulation { Mode = mode };
        peer.Clock.AdvanceBy(TimeSpan.FromSeconds(2));
        using var client = peer.Client();
        using var source = new CancellationTokenSource();
        var task = client.AskAsync(Sample(), source.Token).AsTask();
        Assert.False(task.IsCompleted);
        Assert.Equal(mode == "pending", client.TurnSent);
        Assert.Equal(TimeSpan.FromSeconds(3), peer.Timer.Due);
        Assert.Equal("busy", (await Assert.ThrowsAsync<CodexFailure>(() => client.AskAsync(Sample("9"), default).AsTask())).Code);
        if (cancel) source.Cancel();
        else peer.Timer.Fire();
        Assert.Equal(cancel ? AdapterFailure.Cancelled : AdapterFailure.Timeout,
            (await Assert.ThrowsAsync<CodexFailure>(() => task)).Kind);
        Assert.True(peer.Closed);
    }

    [Theory]
    [InlineData(4999, false)]
    [InlineData(5000, false)]
    [InlineData(5001, false)]
    [InlineData(4999, true)]
    public async Task CompletionBoundary(int ms, bool cancel)
    {
        using var source = new CancellationTokenSource();
        var peer = new Simulation();
        peer.Complete = () => { peer.Clock.AdvanceTo(TimeSpan.FromMilliseconds(ms)); if (cancel) source.Cancel(); };
        using var client = peer.Client();
        var task = client.AskAsync(Sample(), source.Token).AsTask();
        if (ms < 5000 && !cancel) Assert.Equal("a", (await task).ActionId);
        else Assert.Equal(cancel ? AdapterFailure.Cancelled : AdapterFailure.Timeout,
            (await Assert.ThrowsAsync<CodexFailure>(() => task)).Kind);
        Assert.Equal(TimeSpan.FromMilliseconds(ms), client.Elapsed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BeforeStart(bool cancel)
    {
        var peer = new Simulation();
        if (!cancel) peer.Clock.AdvanceTo(TimeSpan.FromSeconds(5));
        using var client = peer.Client();
        Assert.Equal(cancel ? "cancelled" : "timeout", (await Assert.ThrowsAsync<CodexFailure>(() =>
            client.AskAsync(Sample(), new CancellationToken(cancel)).AsTask())).Code);
        Assert.Empty(peer.Methods);
    }

    [Fact]
    public async Task FreshThreadAndAccessRecheck()
    {
        var peer = new Simulation();
        using var client = peer.Client();
        await client.AskAsync(Sample(), default);
        peer.Answer = Answer.Replace("/8", "/9");
        await client.AskAsync(Sample("9"), default);
        Assert.Single(peer.Methods, m => m == "initialize");
        Assert.Single(peer.Methods, m => m == "thread/unsubscribe");
        peer.Mode = "unknown";
        Assert.Equal("unknown_quota", (await Assert.ThrowsAsync<CodexFailure>(() =>
            client.AskAsync(Sample("10"), default).AsTask())).Code);
        Assert.Equal(3, peer.Methods.Count(m => m == "account/read"));
        Assert.Equal(2, peer.Methods.Count(m => m == "turn/start"));
    }

    [Fact]
    public async Task DenyReusedThread()
    {
        var peer = new Simulation();
        using var client = peer.Client();
        await client.AskAsync(Sample(), default);
        peer.Mode = "reuse";
        Assert.Equal("unsafe_thread", (await Assert.ThrowsAsync<CodexFailure>(() =>
            client.AskAsync(Sample("9"), default).AsTask())).Code);
        Assert.Single(peer.Methods, m => m == "turn/start");
    }

    [Fact]
    public async Task EmptyFacts()
    {
        var req = Sample();
        var empty = Request.Create(req.DecisionId, req.State, req.Actions, new Dictionary<string, Fact>(), req.Akagi);
        var peer = new Simulation { Answer = Answer.Replace("\"f1\"", "") };
        using var client = peer.Client();
        Assert.Empty((await client.AskAsync(empty, default)).FactIds);
        var facts = peer.Turn.GetProperty("outputSchema").GetProperty("properties").GetProperty("fact_ids");
        Assert.Equal(0, facts.GetProperty("maxItems").GetInt32());
        Assert.False(facts.GetProperty("items").TryGetProperty("enum", out _));
    }

    [Fact]
    public async Task DisposeCancelsPendingRead()
    {
        var peer = new Simulation { Mode = "read" };
        var client = peer.Client();
        var pending = client.AskAsync(Sample(), default).AsTask();
        client.Dispose();
        Assert.Equal("cancelled", (await Assert.ThrowsAsync<CodexFailure>(() => pending)).Code);
        Assert.True(peer.Closed);
        Assert.Equal("cancelled", (await Assert.ThrowsAsync<CodexFailure>(() =>
            client.AskAsync(Sample("9"), default).AsTask())).Code);
    }

    [Fact]
    public async Task NoRetryRecoverNext()
    {
        var first = new Simulation { Mode = "disconnect" };
        var next = new Simulation { Answer = Answer.Replace("/8", "/9") };
        var peers = new Queue<Simulation>([first, next]);
        using var client = new DecisionClient(peers.Dequeue, first.Clock, first.Timer, _ => TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<CodexFailure>(() => client.AskAsync(Sample(), default).AsTask());
        foreach (var n in new[] { "8", "08", "7" })
            Assert.Equal("duplicate_or_stale", (await Assert.ThrowsAsync<CodexFailure>(() =>
                client.AskAsync(Sample(n), default).AsTask())).Code);
        Assert.Single(peers);
        Assert.True(first.Closed);
        Assert.Equal("sample/1/9", (await client.AskAsync(Sample("9"), default)).DecisionId);
    }
}
