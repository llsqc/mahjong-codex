using System.Runtime.CompilerServices;
using System.Text.Json;
using Xunit;

namespace MahjongCodex.Domain.Tests;

internal sealed class ManualTime : TimeProvider
{
    public long Milliseconds { get; set; } = 1234;
    public override long TimestampFrequency => 1000;
    public override long GetTimestamp() => Milliseconds;
}

internal sealed class MockSource(TableSnapshot snapshot) : ITableSource
{
    public TableSession Session => snapshot.Session;
    public bool Closed { get; private set; }
    public async IAsyncEnumerable<TableSnapshot> ReadAsync([EnumeratorCancellation] CancellationToken token)
    {
        await Task.CompletedTask;
        token.ThrowIfCancellationRequested();
        yield return snapshot;
    }

    public ValueTask DisposeAsync()
    {
        Closed = true;
        return ValueTask.CompletedTask;
    }
}

internal sealed class MockClient : ICodexClient
{
    public string? Sent { get; private set; }
    public ValueTask<Answer> AskAsync(Request request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Sent = request.ToJson();
        return ValueTask.FromResult(Answer.FromJson(Samples.Fixture()["answer"]!.ToJsonString()));
    }
}

public sealed class SessionTests
{
    private readonly Request request = Request.FromFixture(Samples.Example);
    private readonly ManualTime time = new();
    private static Event Draw(int actor, int seq, string? tile) =>
        Event.FromJson(JsonSerializer.Serialize(new
        {
            match_id = "sample", hand_id = "1", actor, seq, kind = "draw", payload = new { tile }
        }));

    private TableSnapshot Turn(TableSourceKind source = TableSourceKind.AkagiLog, long generation = 1,
        SyncStatus sync = SyncStatus.Synchronized, bool live = true, bool complete = true, bool prefix = true) =>
        new(new(source, generation), 2, sync, live, request.State, [Draw(0, 0, "9m")], prefix,
            request.DecisionId, new(request.Actions, complete, []), TimeSpan.FromSeconds(5));

    [Xunit.Fact]
    public void SessionSourceWindowAndTimeMustAllMatch()
    {
        var clock = new MonotonicClock(time);
        var web = Turn();
        var bot = new BoundReference(web.Key!, ReferenceSource.BotReaction, request.Akagi);
        var steam = Turn(TableSourceKind.SteamVision);
        var worker = new BoundReference(steam.Key!, ReferenceSource.LocalWorker, request.Akagi);
        Assert.True(web.Accepts(bot, clock, default));
        Assert.True(steam.Accepts(worker, clock, default));
        Assert.False(steam.Accepts(bot, clock, default));
        Assert.False(web.Accepts(worker, clock, default));
        Assert.False(steam.Accepts(bot with { Key = steam.Key! }, clock, default));
        Assert.False(web.Accepts(worker with { Key = web.Key! }, clock, default));
        Assert.False(Turn(TableSourceKind.SteamVision, prefix: false).Accepts(worker, clock, default));
        Assert.False(Turn(generation: 2).Accepts(bot, clock, default));
        Assert.False(Turn(live: false).Accepts(bot, clock, default));
        Assert.False(Turn(complete: false).Accepts(bot, clock, default));
        Assert.False(Turn(sync: SyncStatus.Desynchronized).Accepts(bot, clock, default));
        Assert.False(Turn(sync: SyncStatus.Waiting).Accepts(bot, clock, default));
        Assert.False(web.Accepts(bot with { Key = new(web.Session, "sample/1/9") }, clock, default));
        Assert.False(web.Accepts(bot, clock, new CancellationToken(true)));
        time.Milliseconds += 4999;
        Assert.True(web.Accepts(bot, clock, default));
        time.Milliseconds++;
        Assert.False(web.Accepts(bot, clock, default));
    }

    [Xunit.Fact]
    public async Task LocalEnvelopeNeverEntersMockTransport()
    {
        var source = new MockSource(Turn());
        var client = new MockClient();
        await using (source)
        {
            await foreach (var turn in source.ReadAsync(default))
            {
                Assert.Equal(source.Session, turn.Session);
                await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                    await client.AskAsync(request, new CancellationToken(true)));
                Assert.Null(client.Sent);
                request.ValidateAnswer(await client.AskAsync(request, default));
                var expected = Samples.Fixture();
                expected.Remove("answer");
                Assert.True(JsonElement.DeepEquals(JsonElement.Parse(expected.ToJsonString()),
                    JsonElement.Parse(client.Sent!)));
            }
        }
        Assert.True(source.Closed);
    }

    [Xunit.Fact]
    public void VisiblePrefixRejectsGapsPrivateDrawsAndCrossHandEvents()
    {
        var first = Draw(0, 5, "9m");
        var next = Draw(1, 6, null);
        var events = new List<Event> { first, next };
        var prefix = Event.Prefix(events, 0);
        events.Clear();
        Assert.Equal(2, prefix.Length);
        foreach (var last in new[] { first, Draw(1, 7, null), Draw(1, 6, "0m"),
            Event.FromJson(next.ToJson().Replace("\"hand_id\":\"1\"", "\"hand_id\":\"2\"")) })
            Assert.Throws<ContractException>(() => Event.Prefix([first, last], 0));
        Assert.Throws<ContractException>(() => Event.FromJson(first.ToJson().Replace("draw", "start_game")));
    }

    [Xunit.Fact]
    public void SignaturesPreserveRedIdentityAndRequireUniqueMatch()
    {
        var pon = Action.FromJson("""{"id":"p","kind":"pon","target":3,"tile":"5m","consumed":["0m","5m"]}""");
        Assert.Same(pon, Action.MatchSignature(
            """{"kind":"pon","target":3,"tile":"5m","consumed":["5m","0m"]}""", [pon]));
        Assert.Throws<ContractException>(() => Action.MatchSignature(
            """{"kind":"pon","target":3,"tile":"5m","consumed":["5m","5m"]}""", [pon]));
        var a = Action.FromJson("""{"id":"a","kind":"riichi","tile":"5p","tsumogiri":false}""");
        var b = Action.FromJson("""{"id":"b","kind":"riichi","tile":"5p","tsumogiri":true}""");
        const string partial = """{"kind":"riichi","tile":"5p"}""";
        Assert.Same(a, Action.MatchSignature(partial, [a]));
        Assert.Throws<ContractException>(() => Action.MatchSignature(partial, [a, b]));
    }

    [Xunit.Fact]
    public void KakanCountsOriginalCalledTileOnlyOnce()
    {
        var state = Samples.Fixture()["state"]!;
        state["history_complete"] = true;
        state["discards"]![0] = System.Text.Json.Nodes.JsonNode.Parse("""[{"tile":"0s","called_by":1}]""");
        state["melds"]![1] = System.Text.Json.Nodes.JsonNode.Parse(
            """[{"kind":"kakan","target":0,"tile":"5s","consumed":["0s","5s","5s"]}]""");
        Assert.Equal("kakan", State.FromJson(state.ToJsonString()).Melds[1][0].Kind);
        state["discards"]![0]![0]!["tile"] = "1s";
        Assert.Throws<ContractException>(() => State.FromJson(state.ToJsonString()));
    }
}
