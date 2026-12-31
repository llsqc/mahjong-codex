using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Parity;
using MahjongCodex.Scoring;
using MahjongCodex.Strategy;
using Xunit;

namespace MahjongCodex.Decision.Tests;

public sealed partial class DecisionTests
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    private static readonly JsonElement Oracle = JsonElement.Parse(File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "../../../../../../tests/TASK-091/turns.json")));
    private static readonly TableSession Session = new(TableSourceKind.AkagiLog, 1);
    private static readonly TimeSpan Start = TimeSpan.FromSeconds(10);
    private static readonly ActionWindow Draw = new("draw", null, null, []);
    private static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);

    private static TableSnapshot[] Turns(string id = "state.east_only", List<DecisionContext>? contexts = null)
    {
        var input = Cases[id].Input;
        if (id.StartsWith("sources.")) input = input.GetProperty("AkagiLog");
        var tracker = new Tracker(Session, input.GetProperty("match_id").GetString()!,
            input.GetProperty("match_format").GetString()!);
        List<TableSnapshot> result = [];
        foreach (var r in input.GetProperty("rows").EnumerateArray())
        {
            if (r.GetProperty("kind").GetString() != "mjai_event") continue;
            var turn = tracker.Feed(new(RowKind.MjaiEvent, r.GetProperty("epoch").GetInt64(),
                r.GetProperty("seq").GetInt64(), TimeSpan.FromSeconds(r.GetProperty("seen").GetDouble()),
                r.GetProperty("live").GetBoolean(), r.GetProperty("data")));
            if (turn.Key != null)
            {
                result.Add(turn);
                contexts?.Add(tracker.Context!);
            }
        }
        return result.ToArray();
    }

    private static BoundReference Ref(TableSnapshot t, string id = "a1") =>
        new(t.Key!, t.Session.Source == TableSourceKind.AkagiLog ? ReferenceSource.BotReaction : ReferenceSource.LocalWorker,
            Reference.FromJson(JsonSerializer.Serialize(new
            { decision_id = t.Key!.DecisionId, action_id = id, ranked = new[] { id } })));

    private static Answer Reply(Request r, string id = "a1", string[]? cited = null, string? key = null) =>
        Answer.FromJson(JsonSerializer.Serialize(new { decision_id = key ?? r.DecisionId, action_id = id,
            fact_ids = cited ?? [], reason = "不可信的模型原文" }));

    private sealed class Client(Func<Request, CancellationToken, ValueTask<Answer>> respond) : ICodexClient
    {
        public List<Request> Requests { get; } = [];
        public ValueTask<Answer> AskAsync(Request request, CancellationToken token)
        {
            Requests.Add(request);
            return respond(request, token);
        }
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task ContextMustMatchAfterCall(string format)
    {
        List<DecisionContext> contexts = [];
        var t = Assert.Single(Turns("sources.pon_" + format, contexts));
        var context = Assert.Single(contexts);
        var client = new Client((r, _) => new(Reply(r)));
        var clock = new ManualClock(Start);
        using (var wrong = new Scheduler(Session, clock, new Timers(), client))
        {
            var stale = context with { Prefix = context.Prefix with { Ended = true } };
            Assert.Null(await wrong.DecideAsync(t, Ref(t), new Opportunity(context.Window, Start, Context: stale)));
            Assert.Empty(client.Requests);
        }
        using var app = new Scheduler(Session, clock, new Timers(), client);
        var advice = await app.DecideAsync(t, Ref(t), new Opportunity(context.Window, Start, Context: context));
        Assert.Equal(AdviceSource.Cloud, advice?.Source);
        Assert.Equal(11, Assert.Single(client.Requests).Actions.Length);
    }

    [Theory]
    [InlineData("accepted")]
    [InlineData("illegal")]
    [InlineData("stale")]
    [InlineData("missing_fact")]
    public void Verify(string sample)
    {
        var data = Cases["verify." + sample];
        var request = Request.FromJson(data.Input.GetProperty("request").GetRawText());
        var answer = Answer.FromJson(data.Input.GetProperty("answer").GetRawText());
        data.AssertExpected(JsonSerializer.SerializeToElement(Evidence.Verify(request, answer)?.Json));
        if (sample == "accepted")
        {
            var forged = Request.Create(request.DecisionId, request.State, request.Actions,
                new Dictionary<string, Fact> { ["ukeire.a"] = Fact.FromJson(
                    request.Facts["ukeire.a"].ToJson().Replace("8", "9")) }, request.Akagi);
            Assert.Null(Evidence.Verify(forged, answer));
        }
    }

    [Theory]
    [InlineData("normal_east_only")]
    [InlineData("missing_east_only")]
    [InlineData("cancel_east_only")]
    [InlineData("timeout_east_only")]
    [InlineData("expired_east_only")]
    [InlineData("normal_hanchan")]
    [InlineData("missing_hanchan")]
    [InlineData("cancel_hanchan")]
    [InlineData("timeout_hanchan")]
    [InlineData("expired_hanchan")]
    public async Task Delivery(string sample)
    {
        string id = "decision." + sample;
        var data = Cases[id];
        var turn = Assert.Single(Turns(id));
        var clock = new ManualClock(Start);
        using var stop = new CancellationTokenSource();
        var client = new Client((r, _) =>
        {
            switch (data.Input.GetProperty("mock").GetString())
            {
                case "cancel": clock.AdvanceBy(Ms(125)); stop.Cancel(); break;
                case "timeout": clock.AdvanceBy(Ms(4500)); break;
            }
            return new(Reply(r));
        });
        using var app = new Scheduler(Session, clock, new Timers(), client);
        var reference = sample.StartsWith("missing") ? null : Ref(turn);
        ParityAssert.Equal(id, data.Expected.GetProperty("reference"), JsonSerializer.SerializeToElement(reference?.Value.Json));
        var opportunity = new Opportunity(Draw, Start, TimeSpan.FromSeconds(data.Input.GetProperty("deadline").GetDouble()));
        var advice = await app.DecideAsync(turn, reference, opportunity, stop.Token);
        Assert.Null(await app.DecideAsync(turn, reference, opportunity));
        Assert.Equal(data.Expected.GetProperty("request_count").GetInt32(), client.Requests.Count);
        List<object> delivered = [];
        if (advice != null)
        {
            var other = turn.Legal!.Actions.Single(a => a.Id == advice.Reference!.Value.ActionId);
            bool cloud = advice.Source == AdviceSource.Cloud;
            Assert.True(cloud || advice.Source == AdviceSource.Akagi);
            delivered.Add(new
            {
                decision_id = advice.Key.DecisionId, source = cloud ? "cloud" : "fallback",
                action = advice.Action.Json, reason = advice.Reason, fallback_reason = advice.FallbackReason,
                elapsed_ms = advice.Elapsed.TotalMilliseconds, reference = other.Json,
                agrees = cloud ? (bool?)(other == advice.Action) : null, applied_style = advice.AppliedStyle
            });
        }
        ParityAssert.Equal(id, data.Expected.GetProperty("delivered"), JsonSerializer.SerializeToElement(delivered));
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task EveryTurn(string format)
    {
        var turns = Turns("state." + format);
        Assert.Equal(2, turns.Length);
        var client = new Client((r, _) => new(Reply(r, "a0", ["ukeire.a1"])));
        using var app = new Scheduler(Session, new ManualClock(Start), new Timers(), client);
        var room = new MatchRules(30000, 4, "negative", true, "tenpai", true, true, true, true, true,
            "leader", [0, 1, 2, 3]);
        foreach (var t in turns)
        {
            var advice = await app.DecideAsync(t, Ref(t), new Opportunity(Draw, Start, Goal: new("保二", room)));
            Assert.Equal(AdviceSource.Cloud, advice!.Source);
            Assert.Same(t.Legal!.Actions[0], advice.Action);
            var request = client.Requests.Last();
            Assert.Equal(request.Facts["ukeire.a0"].Text, advice.Reason);
            var oracle = Oracle.GetProperty($"state.{format}/{request.DecisionId}");
            ParityAssert.Equal(format, oracle.GetProperty("facts"),
                JsonSerializer.SerializeToElement(request.Facts.ToDictionary(p => p.Key, p => p.Value.Json)));
            var expected = Cases["state." + format].Expected.EnumerateArray().Single(x =>
                x.GetProperty("decision_id").GetString() == request.DecisionId);
            ParityAssert.Equal(format, expected.GetProperty("state"), request.State.Json);
            ParityAssert.Equal(format, expected.GetProperty("legal").GetProperty("actions"),
                JsonSerializer.SerializeToElement(request.Actions.Select(a => a.Json)));
        }
        Assert.Equal(2, client.Requests.Count);
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task RealOfflineRank(string format)
    {
        var clock = new ManualClock(Start);
        var search = new Search(clock);
        using var app = new Scheduler(Session, clock, new Timers(), search: search);
        foreach (var t in Turns("state." + format))
        {
            var advice = await app.DecideAsync(t, null, CancellationToken.None);
            Assert.Equal(AdviceSource.Offline, advice?.Source);
            var oracle = Oracle.GetProperty($"state.{format}/{t.Key!.DecisionId}");
            var order = oracle.GetProperty("order");
            var ranked = search.Rank(t, t.Deadline, default);
            ParityAssert.Equal(format, order, JsonSerializer.SerializeToElement(ranked.Select(c => c.Action.Id)));
            Assert.Equal(order[0].GetString(), advice!.Action.Id);
            Assert.Equal(oracle.GetProperty("facts").GetProperty("ukeire." + advice.Action.Id)
                .GetProperty("text").GetString(), advice.Reason);
        }
    }
}
