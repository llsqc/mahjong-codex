using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Akagi.Tests;

public class WorkerTests
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    private readonly ManualClock clock = new();
    private const string Red = """{"kind":"discard","tile":"0m","tsumogiri":false}""";
    private const string Other = """{"kind":"discard","tile":"1m","tsumogiri":false}""";

    private static TableSnapshot Turn(string format = "east_only", string hand = "h1", long generation = 1,
        TableSourceKind source = TableSourceKind.SteamVision, bool live = true, bool complete = true,
        bool legal = true, SyncStatus sync = SyncStatus.Synchronized, int deadline = 5000)
    {
        var sample = Cases["sources.pon_" + format].Expected.GetProperty("SteamVision");
        var state = State.FromJson(sample.GetProperty("state").GetRawText());
        var actions = sample.GetProperty("actions").EnumerateArray()
            .Select(a => Action.FromJson(a.GetRawText())).ToImmutableArray();
        Event Row(int seq, int actor, string kind, object payload) => Event.FromJson(JsonSerializer.Serialize(
            new { match_id = "synthetic", hand_id = hand, seq, actor, kind, payload }));
        return new(new(source, generation), 5, sync, live, state,
            [Row(0, 0, "draw", new { tile = (string?)null }),
             Row(1, 0, "discard", new { tile = "5z", tsumogiri = true }),
             Row(2, 1, "pon", new { tile = "5z", consumed = new[] { "5z", "5z" }, target = 0 })],
            complete, $"synthetic/{hand}/5", new(actions, legal, []), TimeSpan.FromMilliseconds(deadline));
    }

    private static ReplayContext Context(TableSnapshot turn)
    {
        var node = JsonNode.Parse(turn.State!.ToJson())!;
        node["hand"]!.AsArray().Add("5z");
        node["hand"]!.AsArray().Add("5z");
        node["remaining"] = 70;
        node["discards"]![0] = new JsonArray();
        node["melds"]![1] = new JsonArray();
        return new(turn.Key!, State.FromJson(node.ToJsonString()), []);
    }

    private sealed class Fake : MemoryStream, IChild
    {
        internal List<JsonElement> Frames { get; } = [];
        internal Func<JsonElement, string> Respond = Success;
        internal bool Stopped;
        public bool Exited { get; set; }
        public Stream Input => this;
        public Stream Output { get; private set; } = Stream.Null;
        public override void Flush()
        {
            var bytes = ToArray();
            Assert.Equal((byte)'\n', bytes[^1]);
            Frames.Add(JsonElement.Parse(bytes[..^1]));
            SetLength(0);
            Output = new MemoryStream(Encoding.UTF8.GetBytes(Respond(Frames[^1])));
        }
        protected override void Dispose(bool disposing)
        {
            Stopped = true;
            base.Dispose(disposing);
        }
    }

    private static string Success(JsonElement frame) => JsonSerializer.Serialize(new
    {
        serial = frame.GetProperty("serial").GetInt64(),
        reply = new { decision_id = frame.GetProperty("request").GetProperty("decision_id"),
            first = JsonElement.Parse(Red), ranked = new[] { JsonElement.Parse(Red), JsonElement.Parse(Other),
                JsonElement.Parse(Red) } }
    }) + "\n";

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task FullReplayAndReference(string format)
    {
        var fake = new Fake();
        await using var worker = new LocalWorker(() => fake, clock, Context);
        var turn = Turn(format);
        var result = await worker.AnalyzeAsync(turn, default);
        Assert.True(turn.Accepts(result!, clock, default));
        var sample = Cases["sources.pon_" + format];
        var actions = sample.Expected.GetProperty("SteamVision").GetProperty("actions");
        ParityAssert.Equal(sample.Id, JsonSerializer.SerializeToElement(new
        {
            decision_id = turn.Key!.DecisionId, action_id = actions[0].GetProperty("id"),
            ranked = new[] { actions[0].GetProperty("id"), actions[1].GetProperty("id") }
        }), result!.Value.Json);
        var hidden = Enumerable.Repeat("?", 13).ToArray();
        var own = new[] { "1m","2m","4m","0m","8m","3p","4p","6p","9p","6s","7s","5z","5z" };
        var opening = sample.Input.GetProperty("AkagiLog").GetProperty("rows")[1]
            .GetProperty("data").GetProperty("event");
        object[] events =
        [
            new { type = "start_game", names = new[] { "a","b","c","d" } },
            new { type = "start_kyoku", bakaze = opening.GetProperty("bakaze"), kyoku = opening.GetProperty("kyoku"),
                oya = 0, honba = 0, kyotaku = 0, scores = opening.GetProperty("scores"),
                tehais = new[] { hidden, own, hidden, hidden }, dora_marker = "2p" },
            new { type = "tsumo", actor = 0, pai = "?" },
            new { type = "dahai", actor = 0, pai = "5z", tsumogiri = true },
            new { type = "pon", actor = 1, pai = "5z", consumed = new[] { "5z", "5z" }, target = 0 }
        ];
        ParityAssert.Equal(sample.Id, JsonSerializer.SerializeToElement(new
            { serial = 1, request = new { decision_id = turn.Key.DecisionId, seat = 1, events } }),
            Assert.Single(fake.Frames));
    }

    [Fact]
    public async Task NewHandReplaysFromOpeningAndNewGenerationReplacesChild()
    {
        List<Fake> children = [];
        await using var worker = new LocalWorker(() => { children.Add(new()); return children[^1]; }, clock, Context);
        foreach (var turn in new[] { Turn(), Turn(hand: "h2"), Turn(generation: 2) })
            Assert.Equal(turn.Key, (await worker.AnalyzeAsync(turn, default))!.Key);
        Assert.Equal(2, children.Count);
        Assert.True(children[0].Stopped);
        var frames = children.SelectMany(c => c.Frames).ToArray();
        Assert.Equal(new[] { 1, 2, 3 }, frames.Select(x => x.GetProperty("serial").GetInt32()));
        Assert.All(frames, f => Assert.Equal("start_game", f.GetProperty("request")
            .GetProperty("events")[0].GetProperty("type").GetString()));
    }

    [Fact]
    public async Task IneligibleSnapshotsNeverLaunch()
    {
        await using var worker = new LocalWorker(() => throw new Exception(), clock, Context);
        foreach (var turn in new[] { Turn(source: TableSourceKind.AkagiLog), Turn(live: false),
            Turn(complete: false), Turn(legal: false), Turn(sync: SyncStatus.Desynchronized), Turn(deadline: 0) })
            Assert.Null(await worker.AnalyzeAsync(turn, default));
    }

    [Theory]
    [InlineData("missing", AdapterFailure.Unsupported)]
    [InlineData("key", AdapterFailure.Invalid)]
    [InlineData("marker", AdapterFailure.Invalid)]
    public async Task RequireBoundOpeningBeforeLaunch(string fault, AdapterFailure failure)
    {
        ReplayContext? Resolve(TableSnapshot turn) => fault switch
        {
            "missing" => null,
            "key" => Context(Turn(generation: 2)),
            _ => Context(turn) with { Markers = [new(3, "reach", 0)] }
        };
        await using var worker = new LocalWorker(() => throw new Exception(), clock, Resolve);
        Assert.Equal(failure, (await Assert.ThrowsAsync<WorkerException>(
            () => worker.AnalyzeAsync(Turn(), default).AsTask())).Failure);
    }

    [Theory]
    [InlineData("serial", AdapterFailure.Invalid)]
    [InlineData("id", AdapterFailure.Invalid)]
    [InlineData("duplicate", AdapterFailure.Invalid)]
    [InlineData("oversize", AdapterFailure.Invalid)]
    [InlineData("partial", AdapterFailure.Invalid)]
    [InlineData("extra", AdapterFailure.Invalid)]
    [InlineData("badFirst", AdapterFailure.Invalid)]
    [InlineData("mismatch", AdapterFailure.Invalid)]
    [InlineData("error", AdapterFailure.Unsupported)]
    [InlineData("exit", AdapterFailure.Unavailable)]
    [InlineData("eof", AdapterFailure.Unavailable)]
    [InlineData("pipe", AdapterFailure.Unavailable)]
    [InlineData("late", AdapterFailure.Timeout)]
    public async Task DiscardFailedChildWithoutRetry(string fault, AdapterFailure expected)
    {
        var bad = new Fake();
        bad.Respond = frame =>
        {
            var good = Success(frame);
            switch (fault)
            {
                case "serial": return good.Replace("\"serial\":1", "\"serial\":0");
                case "id": return good.Replace("h1", "old");
                case "duplicate": return "{\"serial\":1," + good[1..];
                case "oversize": return new string(' ', 65536) + good;
                case "partial": return good.TrimEnd();
                case "extra": return good + good;
                case "badFirst": return good.Replace("0m", "9s");
                case "mismatch": return good.Replace("[" + Red, "[" + Other);
                case "error": return "{\"serial\":1,\"reply\":{\"error\":\"unsupported\"}}\n";
                case "exit": bad.Exited = true; return good;
                case "eof": return "";
                case "pipe": throw new IOException("private");
                default: clock.AdvanceBy(TimeSpan.FromMilliseconds(1500)); return good;
            }
        };
        var next = new Fake();
        int starts = 0;
        await using var worker = new LocalWorker(() => ++starts == 1 ? bad : next, clock, Context);
        var failure = await Assert.ThrowsAsync<WorkerException>(() => worker.AnalyzeAsync(Turn(), default).AsTask());
        Assert.Equal(expected, failure.Failure);
        Assert.True(bad.Stopped);
        Assert.Equal(1, starts);
        Assert.NotNull(await worker.AnalyzeAsync(Turn(hand: "h2"), default));
        Assert.Equal(2, Assert.Single(next.Frames).GetProperty("serial").GetInt32());
    }

    private sealed class Trigger : TimeProvider, ITimer
    {
        public TimeSpan Due { get; private set; }
        public System.Action Fire { get; private set; } = null!;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Due = dueTime;
            Fire = () => callback(state);
            return this;
        }
        public bool Change(TimeSpan dueTime, TimeSpan period) => false;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("timeout")]
    [InlineData("cancel")]
    [InlineData("close")]
    public async Task BlockedExchangeAndQueue(string mode)
    {
        var trigger = new Trigger();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fake = new Fake
        {
            Respond = frame =>
            {
                entered.SetResult();
                release.Task.GetAwaiter().GetResult();
                return Success(frame);
            }
        };
        var fresh = new Fake();
        await using var worker = new LocalWorker(() => fake.Stopped ? fresh : fake, clock, Context, trigger);
        using var cancel = new CancellationTokenSource();
        try
        {
            var active = worker.AnalyzeAsync(Turn(deadline: 300), cancel.Token).AsTask();
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(TimeSpan.FromMilliseconds(300), trigger.Due);
            var fire = trigger.Fire;
            using var waiting = new CancellationTokenSource();
            var queued = worker.AnalyzeAsync(Turn(hand: "h2"), waiting.Token).AsTask();
            waiting.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
            Assert.False(fake.Stopped);
            Assert.Single(fake.Frames);

            if (mode == "timeout")
            {
                fire();
                Assert.Equal(AdapterFailure.Timeout, (await Assert.ThrowsAsync<WorkerException>(() => active)).Failure);
            }
            else
            {
                if (mode == "close") await worker.DisposeAsync();
                else cancel.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => active);
            }
            Assert.True(fake.Stopped);
            if (mode == "close")
                await Assert.ThrowsAsync<ObjectDisposedException>(() => worker.AnalyzeAsync(Turn(), default).AsTask());
            else
                Assert.NotNull(await worker.AnalyzeAsync(Turn(hand: "h2"), default));
        }
        finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task ReplayMarkersAtTheirOriginalPositions()
    {
        var original = Turn();
        var events = original.Prefix.SetItem(1, Event.FromJson(original.Prefix[1].ToJson()
            .Replace("\"discard\"", "\"riichi\"")));
        var state = JsonNode.Parse(original.State!.ToJson())!;
        state["riichi"]![0] = true;
        state["scores"]![0] = 27000;
        state["sticks"] = 1;
        var turn = new TableSnapshot(original.Session, 7, original.Sync, true, State.FromJson(state.ToJsonString()),
            events, true, "synthetic/h1/7", original.Legal, original.Deadline);
        var replay = Context(original) with
        {
            Key = turn.Key!, Markers = [new(1, "reach", 0), new(2, "reach_accepted", 0)]
        };
        var fake = new Fake();
        await using var worker = new LocalWorker(() => fake, clock, _ => replay);
        Assert.NotNull(await worker.AnalyzeAsync(turn, default));
        var rows = Assert.Single(fake.Frames).GetProperty("request").GetProperty("events");
        Assert.Equal(new[] { "start_game", "start_kyoku", "tsumo", "reach", "dahai", "reach_accepted", "pon" },
            rows.EnumerateArray().Select(row => row.GetProperty("type").GetString()));
        Assert.Equal(28000, rows[1].GetProperty("scores")[0].GetInt32());
        Assert.Equal(0, rows[1].GetProperty("kyotaku").GetInt32());
    }

    [Fact]
    public async Task FailedLaunchIsSanitized()
    {
        await using var worker = new LocalWorker(() => throw new IOException("private"), clock, Context);
        var error = await Assert.ThrowsAsync<WorkerException>(() => worker.AnalyzeAsync(Turn(), default).AsTask());
        Assert.Equal(AdapterFailure.Unavailable, error.Failure);
        Assert.DoesNotContain("private", error.ToString());
    }

    [Fact]
    public async Task CancelDuringLaunchReapsLateChildBeforeDisposalCompletes()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        using var cancel = new CancellationTokenSource();
        var fake = new Fake();
        await using var worker = new LocalWorker(() =>
        {
            entered.SetResult();
            release.Wait();
            return fake;
        }, clock, Context, new Trigger());
        try
        {
            var pending = worker.AnalyzeAsync(Turn(), cancel.Token).AsTask();
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        }
        finally { release.Set(); }
        await worker.DisposeAsync();
        Assert.True(fake.Stopped);
        Assert.Empty(fake.Frames);
    }

    [Fact]
    public async Task SecondaryNullAndUnknownDoNotReplaceFirst()
    {
        var fake = new Fake { Respond = frame => Success(frame)
            .Replace(Other + "," + Red, "null,{\"kind\":\"pass\"}") };
        await using var worker = new LocalWorker(() => fake, clock, Context);
        var result = await worker.AnalyzeAsync(Turn(), default);
        Assert.Equal("a0", Assert.Single(result!.Value.Ranked));
    }
}
