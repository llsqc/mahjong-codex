using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using MahjongCodex.Scoring;
using Xunit;

namespace MahjongCodex.Decision.Tests;

public sealed partial class DecisionTests
{
    private sealed class Worker : ILocalWorker
    {
        public int Calls { get; private set; }
        public ValueTask<BoundReference?> AnalyzeAsync(TableSnapshot turn, CancellationToken token)
        {
            Calls++;
            return new(Ref(turn));
        }
        public ValueTask DisposeAsync() => default;
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("foreign")]
    [InlineData("wrong_source")]
    [InlineData("stale")]
    [InlineData("unranked")]
    [InlineData("incomplete")]
    [InlineData("subset")]
    [InlineData("rebound")]
    [InlineData("history")]
    [InlineData("desync")]
    [InlineData("prefix")]
    [InlineData("stopped")]
    [InlineData("expired")]
    [InlineData("wrong_window")]
    [InlineData("wrong_event")]
    public async Task RejectBeforeSend(string fault)
    {
        var t = Turns()[0];
        var legal = t.Legal!;
        var actions = legal.Actions;
        if (fault == "incomplete") legal = legal with { Complete = false };
        if (fault == "subset") legal = legal with { Actions = actions.RemoveAt(2) };
        if (fault == "rebound")
        {
            var swapped = actions.SetItem(0, Domain.Action.FromJson(actions[1].ToJson().Replace("a1", "a0")))
                .SetItem(1, Domain.Action.FromJson(actions[0].ToJson().Replace("a0", "a1")));
            legal = legal with { Actions = swapped };
        }
        t = new(Session, t.Sequence, fault == "desync" ? SyncStatus.Desynchronized : t.Sync,
            fault != "history", t.State, fault == "wrong_event" ?
                [Event.FromJson(t.Prefix[0].ToJson().Replace("0p", "1p"))] : t.Prefix,
            fault != "prefix", t.Key!.DecisionId, legal, t.Deadline);
        BoundReference? reference = fault switch
        {
            "missing" => null,
            "foreign" => Ref(t) with { Key = new(new(Session.Source, 2), t.Key!.DecisionId) },
            "wrong_source" => Ref(t) with { Source = ReferenceSource.LocalWorker },
            "stale" => Ref(t) with { Value = Ref(Turns()[1]).Value },
            "unranked" => Ref(t, "missing"),
            _ => Ref(t)
        };
        var client = new Client((r, _) => new(Reply(r)));
        await using var worker = new Worker();
        using var app = new Scheduler(Session, new ManualClock(fault == "expired" ? t.Deadline : Start),
            new Timers(), client, worker);
        Assert.Null(await app.DecideAsync(t, reference,
            new Opportunity(fault == "wrong_window" ? Draw with { Buttons = ["riichi"] } : Draw, Start),
            new CancellationToken(fault == "stopped")));
        Assert.Empty(client.Requests);
        Assert.Equal(0, worker.Calls);
    }

    [Theory]
    [InlineData("east_only", "预定末局")]
    [InlineData("hanchan", "常规局")]
    public async Task EastFourth(string format, string calendar)
    {
        var turn = Turns("state." + format)[0];
        var data = System.Text.Json.Nodes.JsonNode.Parse(turn.State!.ToJson())!;
        data["round_wind"] = "E";
        data["round_number"] = 4;
        data["riichi"]![1] = true;
        data["discards"]![1] = new System.Text.Json.Nodes.JsonArray("3m");
        var declaration = Event.FromJson(JsonSerializer.Serialize(new
        {
            match_id = "synthetic", hand_id = "1", actor = 1, seq = 0, kind = "riichi",
            payload = new { tile = "3m", tsumogiri = false }
        }));
        var draw = Event.FromJson(JsonSerializer.Serialize(new
        {
            match_id = "synthetic", hand_id = "1", actor = 0, seq = 1, kind = "draw",
            payload = new { tile = "0p" }
        }));
        var s = State.FromJson(data.ToJsonString());
        var legal = new Rules().Enumerate(s, Draw, [declaration, draw]);
        var t = new TableSnapshot(Session, 3, turn.Sync, true, s, [declaration, draw], true,
            turn.Key!.DecisionId, legal, turn.Deadline);
        var client = new Client((r, _) => new(Reply(r, "a1", ["ukeire.a1", "defense.1.a1"])));
        using var app = new Scheduler(Session, new ManualClock(Start), new Timers(), client);
        var room = new MatchRules(30000, 4, "negative", true, "tenpai", true, true, true, true, true,
            "leader", [0, 1, 2, 3]);
        var advice = await app.DecideAsync(t, Ref(t), new Opportunity(Draw, Start, Goal: new("避四", room)));
        var facts = Assert.Single(client.Requests).Facts;
        Assert.StartsWith(calendar, facts["endgame.standing.a1"].Text);
        Assert.Equal("estimate", facts["endgame.risk.1.a1"].Precision);
        Assert.Contains("未确认现物，仍需防范荣和", advice!.Reason);
    }

    [Fact]
    public async Task OnlyVisionUsesWorker()
    {
        var t = Turns()[0];
        var source = new TableSession(TableSourceKind.SteamVision, 7);
        var vision = new TableSnapshot(source, t.Sequence, t.Sync, true, t.State, t.Prefix, true,
            t.Key!.DecisionId, t.Legal, t.Deadline);
        await using var worker = new Worker();
        var client = new Client((r, _) => new(Reply(r)));
        using var app = new Scheduler(source, new ManualClock(Start), new Timers(), client, worker);
        Assert.Null(await app.DecideAsync(t, Ref(t), CancellationToken.None));
        var advice = await app.DecideAsync(vision, null, CancellationToken.None);
        Assert.Equal(ReferenceSource.LocalWorker, advice!.Reference!.Source);
        Assert.Equal(1, worker.Calls);
        Assert.Single(client.Requests);
    }

    [Theory]
    [InlineData("sync", "unavailable")]
    [InlineData("async", "unavailable")]
    [InlineData("timeout", "timeout")]
    [InlineData("wrong_id", "invalid")]
    [InlineData("wrong_action", "invalid")]
    [InlineData("bad_fact", "invalid")]
    [InlineData("null", "invalid")]
    [InlineData("protocol", "unsupported")]
    [InlineData("cancel", null)]
    [InlineData("adapter_cancel", null)]
    public async Task Failure(string fault, string? code)
    {
        var t = Turns()[0];
        var client = new Client((r, _) => fault switch
        {
            "sync" => throw new IOException("private"),
            "async" => ValueTask.FromException<Answer>(new IOException("private")),
            "timeout" => throw new TimeoutException(),
            "wrong_id" => new(Reply(r, key: "past/1/1")),
            "wrong_action" => new(Reply(r, "missing")),
            "bad_fact" => new(Reply(r, "a0", ["invented"])),
            "null" => new((Answer)null!),
            "cancel" => throw new OperationCanceledException(),
            _ => throw new InvalidOperationException("private")
        });
        using var app = new Scheduler(Session, new ManualClock(Start), new Timers(), client,
            classify: ex => ex is IOException ? AdapterFailure.Unavailable :
                fault == "protocol" ? AdapterFailure.Unsupported : AdapterFailure.Cancelled);
        var result = await app.DecideAsync(t, Ref(t), CancellationToken.None);
        if (code == null) Assert.Null(result);
        else
        {
            Assert.Equal(AdviceSource.Akagi, result!.Source);
            Assert.Equal(code, result.FallbackReason);
            Assert.Same(t.Legal!.Actions[1], result.Action);
            Assert.DoesNotContain("private", result.Reason);
        }
        Assert.Null(await app.DecideAsync(t, Ref(t), CancellationToken.None));
        Assert.Single(client.Requests);
    }

    [Theory]
    [InlineData(6000, 4499, 4500, 4499, "cloud")]
    [InlineData(6000, 2000, 4500, 4500, "timeout")]
    [InlineData(6000, 4500, 0, 4500, "timeout")]
    [InlineData(6000, 2000, 4500, 5000, "none")]
    [InlineData(4000, 1000, 2500, 2500, "timeout")]
    [InlineData(3000, 0, 1500, 1499, "cloud")]
    [InlineData(2999, 0, 2999, 0, "short_time")]
    [InlineData(2200, 0, 2200, 2200, "none")]
    public async Task Absolute(int game, int delay, int cutoff, int reply, string expected)
    {
        var t = Turns()[0];
        var clock = new ManualClock(Start + Ms(delay));
        var client = new Client((r, _) =>
        {
            clock.AdvanceTo(Start + Ms(reply));
            return new(Reply(r, "a0"));
        });
        using var app = new Scheduler(Session, clock, new Timers(), client);
        var result = await app.DecideAsync(t, Ref(t), new Opportunity(Draw, Start, Start + Ms(game)));
        if (cutoff == 0) Assert.Empty(client.Requests);
        else Assert.Equal(Start + Ms(cutoff), Scheduler.DeadlineFor(Assert.Single(client.Requests)));
        Assert.Equal(expected, result == null ? "none" : result.FallbackReason ?? "cloud");
        if (result != null)
        {
            Assert.Equal(Ms(reply), result.Elapsed);
            Assert.Equal(expected == "cloud" ? "a0" : "a1", result.Action.Id);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IgnoredCancellationCannotLeak(bool cancel)
    {
        var turns = Turns();
        var t = turns[0];
        var entered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var late = new TaskCompletionSource<Answer>(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new Client((r, token) => entered.TrySetResult(token) ? new(late.Task) : new(Reply(r)));
        using var stop = new CancellationTokenSource();
        using var app = new Scheduler(Session, new ManualClock(Start), new Timers(), client);
        var old = app.DecideAsync(t, Ref(t), stop.Token);
        var token = await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Null(await app.DecideAsync(t, Ref(t), CancellationToken.None));
        Assert.False(token.IsCancellationRequested);
        if (cancel) stop.Cancel();
        var next = await app.DecideAsync(turns[1], Ref(turns[1]), CancellationToken.None);
        Assert.True(token.IsCancellationRequested);
        Assert.Null(await old);
        late.SetResult(Reply(client.Requests[0]));
        Assert.Equal(turns[1].Key, next!.Key);
        Assert.Null(await app.DecideAsync(t, Ref(t), CancellationToken.None));
        Assert.Equal(2, client.Requests.Count);
    }

    [Theory]
    [InlineData("calls_red", "a0", "用0m、5m碰")]
    [InlineData("calls_red", "a6", "过牌放弃本次吃、碰、大明杠")]
    [InlineData("clear", "a1", "过牌。放弃荣和后临时振听")]
    [InlineData("clear", "a0", "单家和牌收入")]
    public async Task Reaction(string sample, string pick, string reason)
    {
        var data = Cases["actions." + sample];
        var s = State.FromJson(data.Input.GetProperty("state").GetRawText());
        var w = data.Input.GetProperty("window");
        int actor = w.GetProperty("target").GetInt32();
        var tile = w.GetProperty("tile").GetString()!;
        var window = new ActionWindow("discard", actor, new(tile),
            [.. w.GetProperty("buttons").EnumerateArray().Select(b => b.GetString()!)]);
        var last = Event.FromJson(JsonSerializer.Serialize(new { match_id = "test", hand_id = "1", seq = 1,
            actor, kind = "discard", payload = new { tile, tsumogiri = true } }));
        var legal = new Rules().Enumerate(s, window, [last]);
        ParityAssert.Equal(sample, data.Expected.GetProperty("actions"),
            JsonSerializer.SerializeToElement(legal.Actions.Select(a => a.Json)));
        var t = new TableSnapshot(Session, 1, SyncStatus.Synchronized, true, s, [last], true, "test/1/1",
            legal, Start + Ms(5000));
        var client = new Client((r, _) => new(Reply(r, pick)));
        using var app = new Scheduler(Session, new ManualClock(Start), new Timers(), client);
        var room = new MatchRules(30000, 4, "negative", true, "tenpai", true, true, true, true, true,
            "leader", [0, 1, 2, 3]);
        var result = await app.DecideAsync(t, Ref(t), new Opportunity(window, Start, Goal: new("争一", room)));
        Assert.Equal(AdviceSource.Cloud, result?.Source);
        Assert.StartsWith(reason, result!.Reason);
        if (sample == "clear")
        {
            var facts = Assert.Single(client.Requests).Facts;
            Assert.Contains("含供托后", facts["endgame.win.a0"].Text);
            Assert.Equal("estimate", facts["endgame.future.a1"].Precision);
        }
    }
}
