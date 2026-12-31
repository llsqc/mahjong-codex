using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.WebMatch.Tests;

public class MatcherTests
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    private static readonly TableSession Session = new(TableSourceKind.AkagiLog, 7);
    private static WebRow[] Rows(JsonElement input) => input.GetProperty("rows").EnumerateArray()
        .Select(r => new WebRow(r.GetProperty("kind").GetString() == "mjai_event" ?
            RowKind.MjaiEvent : RowKind.BotReaction, r.GetProperty("epoch").GetInt64(),
            r.GetProperty("seq").GetInt64(), TimeSpan.FromSeconds(r.GetProperty("seen").GetDouble()),
            r.GetProperty("live").GetBoolean(), r.GetProperty("data"))).ToArray();

    [Theory]
    [InlineData("match.repeated_east_only")]
    [InlineData("match.repeated_hanchan")]
    [InlineData("match.unresolved_east_only")]
    [InlineData("match.unresolved_hanchan")]
    [InlineData("match.early")]
    [InlineData("match.illegal")]
    [InlineData("match.expired")]
    public void EveryRow(string id)
    {
        var fixture = Cases[id];
        var input = fixture.Input;
        var tracker = new Tracker(Session, input.GetProperty("match_id").GetString()!,
            input.GetProperty("match_format").GetString()!);
        IMatcher matcher = new Matcher();
        var clock = new ManualClock();
        TableSnapshot? turn = null;
        List<object> trace = [];
        foreach (var row in Rows(input))
        {
            clock.AdvanceTo(TimeSpan.FromSeconds(input.GetProperty("now")[trace.Count].GetDouble()));
            if (row.Kind == RowKind.MjaiEvent) turn = tracker.Feed(row);
            if (turn?.Key == null) turn = null;
            var result = matcher.Feed(row, turn, clock.Now);
            if (result != null)
            {
                Assert.Equal(ReferenceSource.BotReaction, result.Source);
                Assert.True(turn!.Accepts(result, clock, default));
            }
            trace.Add(new { decision_id = turn?.Key?.DecisionId, reference = result?.Value.Json });
        }
        fixture.AssertExpected(JsonSerializer.SerializeToElement(trace));
    }

    private static readonly WebRow[] Stream = Rows(Cases["match.repeated_east_only"].Input);
    private static readonly WebRow Draw = Stream[2], Reply = Stream[3];
    private static readonly TimeSpan Now = Draw.Seen;
    private readonly Matcher matcher = new();
    private static TableSnapshot First(TableSession? session = null)
    {
        var tracker = new Tracker(session ?? Session, "synthetic", "east_only");
        tracker.Feed(Stream[0]);
        tracker.Feed(Stream[1]);
        return tracker.Feed(Draw);
    }

    private static WebRow Change(WebRow row, string field, object value)
    {
        var data = row.Data.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
        data[field] = JsonSerializer.SerializeToElement(value);
        return row with { Data = JsonSerializer.SerializeToElement(data) };
    }

    [Theory]
    [InlineData(499, true)]
    [InlineData(500, false)]
    public void EarlyDuplicatesNeverExtendWait(int ms, bool matched)
    {
        Assert.Null(matcher.Feed(Reply with { Seq = 1 }, null, Now));
        var later = Now + TimeSpan.FromMilliseconds(250);
        Assert.Null(matcher.Feed(Reply with { Seq = 2, Seen = later }, null, later));
        var turn = First();
        var at = Now + TimeSpan.FromMilliseconds(ms);
        Assert.Equal(matched, matcher.Feed(Draw, turn, at) != null);
        Assert.Equal(!matched, matcher.Feed(Reply, turn, at) != null);
        Assert.Null(matcher.Feed(Reply with { Seq = 5 }, turn, at));
    }

    [Fact]
    public void ConflictingEarlyRepliesCloseWindow()
    {
        var turn = First();
        matcher.Feed(Reply with { Seq = 1 }, null, Now);
        matcher.Feed(Change(Reply, "action", new { type = "dahai", pai = "1m", tsumogiri = false })
            with { Seq = 2 }, null, Now);
        Assert.Null(matcher.Feed(Draw, turn, Now));
        Assert.Null(matcher.Feed(Reply, turn, Now));
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("gap")]
    [InlineData("event")]
    [InlineData("boundary")]
    [InlineData("epoch")]
    [InlineData("history")]
    public void EarlyBufferDoesNotCross(string reason)
    {
        matcher.Feed(Reply with { Seq = reason is "gap" or "event" or "boundary" ? 1 : 2,
            Live = reason != "history" }, null, Now);
        if (reason == "cancel") matcher.Cancel();
        if (reason == "event") matcher.Feed(Stream[4] with { Seq = 2 }, null, Now);
        if (reason == "boundary") matcher.Feed(Stream[1], null, Now);
        long epoch = reason == "epoch" ? 2 : 1;
        var turn = First();
        Assert.Null(matcher.Feed(Draw with { Epoch = epoch }, turn, Now));
        Assert.NotNull(matcher.Feed(Reply with { Epoch = epoch }, turn, Now));
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("reset")]
    [InlineData("missing")]
    [InlineData("expired")]
    [InlineData("changed")]
    [InlineData("generation")]
    [InlineData("epoch")]
    [InlineData("gap")]
    [InlineData("reorder")]
    [InlineData("history")]
    [InlineData("history_reply")]
    [InlineData("future")]
    [InlineData("rollback")]
    [InlineData("source")]
    public void InvalidWindowCannotReturnReference(string reason)
    {
        var turn = First();
        if (reason == "source")
            turn = new(new(TableSourceKind.SteamVision, 7), 3, turn.Sync, true, turn.State, turn.Prefix,
                true, turn.Key!.DecisionId, turn.Legal, turn.Deadline);
        matcher.Feed(Draw with { Live = reason != "history" }, turn, Now);
        if (reason == "cancel") matcher.Cancel();
        if (reason == "reset") matcher.Reset();
        var current = reason switch
        {
            "missing" => null, "changed" => First(), "generation" => First(new(TableSourceKind.AkagiLog, 8)),
            _ => turn
        };
        var reply = Reply with
        {
            Epoch = reason == "epoch" ? 2 : 1, Live = reason != "history_reply",
            Seq = reason switch { "gap" => 5, "reorder" => 3, _ => 4 },
            Seen = reason == "future" ? Now + TimeSpan.FromTicks(1) : reason == "rollback" ? default : Now
        };
        Assert.Null(matcher.Feed(reply, current, reason switch
        {
            "expired" => turn.Deadline, "rollback" => Now - TimeSpan.FromTicks(1), _ => Now
        }));
    }

    [Fact]
    public void OnlyExactSeatAndRedTriggerConsume()
    {
        var turn = First();
        matcher.Feed(Draw, turn, Now);
        Assert.Null(matcher.Feed(Change(Reply, "actor_id", 1), turn, Now));
        Assert.Null(matcher.Feed(Change(Reply, "trigger", new { type = "tsumo", actor = 0, pai = "5p" })
            with { Seq = 5 }, turn, Now));
        Assert.NotNull(matcher.Feed(Reply with { Seq = 6 }, turn, turn.Deadline - TimeSpan.FromTicks(1)));
    }

    [Theory]
    [InlineData("""{"type":"dahai","actor":1,"pai":"5pr","tsumogiri":true}""")]
    [InlineData("""{"type":"dahai","pai":"5pr","tsumogiri":false}""")]
    [InlineData("""{"type":"dahai","pai":"0p","tsumogiri":true}""")]
    [InlineData("""{"type":"dahai","pai":"5pr","tsumogiri":true,"target":1}""")]
    [InlineData("""{"type":"reach","actor":0}""")]
    [InlineData("""{"type":"none"}""")]
    public void InvalidActionConsumesOnce(string action)
    {
        var turn = First();
        matcher.Feed(Draw, turn, Now);
        Assert.Null(matcher.Feed(Change(Reply, "action", JsonSerializer.Deserialize<JsonElement>(action)), turn, Now));
        Assert.Null(matcher.Feed(Reply with { Seq = 5 }, turn, Now));
    }

    [Theory]
    [InlineData(1200, 1200, true, false)]
    [InlineData(1200, 1199, false, true)]
    [InlineData(400, 1200, false, false)]
    public void CancelPreservesPairAndRequiresProgress(int drawMs, int replyMs, bool early, bool fresh)
    {
        var tracker = new Tracker(Session, "synthetic", "east_only");
        TableSnapshot? turn = null;
        foreach (var row in Stream.Take(11))
        {
            if (row.Kind == RowKind.MjaiEvent) turn = tracker.Feed(row);
            var result = matcher.Feed(row, turn, Now);
            Assert.Equal(row.Seq == 4, result != null);
            if (result != null) matcher.Cancel();
        }
        matcher.Feed(Change(Reply, "ts_ms", replyMs) with { Seq = 12 }, null, Now);
        var draw = Change(Stream[11], "ts_ms", drawMs) with { Seq = 13 };
        turn = tracker.Feed(draw);
        Assert.NotNull(turn.Key);
        Assert.Equal(early, matcher.Feed(draw, turn, Now) != null);
        Assert.Equal(fresh, matcher.Feed(Stream[13], turn, Now) != null);
    }

    [Fact]
    public void GuardReplayRebuildsWithoutReissuing()
    {
        var guard = new WebStream.Guard();
        for (int epoch = 1; epoch <= 2; epoch++)
        {
            if (epoch == 2)
            {
                var reset = new WebRow(RowKind.Reset, epoch, 1, Now, true, default);
                Assert.Equal(GuardOperation.Reset, guard.Feed(reset, Now).Operation);
                matcher.Feed(reset, null, Now);
            }
            var tracker = new Tracker(new(TableSourceKind.AkagiLog, epoch + 6), "synthetic", "east_only");
            TableSnapshot? turn = null;
            foreach (var original in Stream.Take(4))
            {
                var row = original with { Epoch = epoch, Seq = original.Seq + epoch - 1 };
                var gate = guard.Feed(row, Now);
                Assert.Equal(GuardOperation.Apply, gate.Operation);
                row = row with { Live = gate.Allow };
                if (row.Kind == RowKind.MjaiEvent) turn = tracker.Feed(row);
                Assert.Equal(epoch == 1 && row.Kind == RowKind.BotReaction, matcher.Feed(row, turn, Now) != null);
                Assert.Equal(GuardOperation.Drop, guard.Feed(row, Now).Operation);
            }
        }
    }

    [Fact]
    public void PonWindowSelectsExactRedDiscard()
    {
        var rows = Rows(Cases["sources.pon_hanchan"].Input.GetProperty("AkagiLog"));
        var tracker = new Tracker(Session, "synthetic", "hanchan");
        var turn = rows.Select(tracker.Feed).ToArray()[^1];
        matcher.Feed(rows[^1], turn, Now);
        var data = JsonSerializer.SerializeToElement(new
        {
            kind = "bot_reaction", ts_ms = 600, actor_id = 1,
            trigger = rows[^1].Data.GetProperty("event"),
            action = new { type = "dahai", actor = 1, pai = "5mr", tsumogiri = false }
        });
        var result = matcher.Feed(Reply with { Seq = 6, Data = data }, turn, Now);
        Assert.Equal(turn.Legal!.Actions.Single(a => a.Move.Tile?.Code == "0m").Id, result!.Value.ActionId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReachWithoutCutMustBeUnique(bool ambiguous)
    {
        var turn = First();
        var state = State.FromJson(turn.State!.ToJson().Replace("0p", "3p"));
        var draw = Event.FromJson(turn.Prefix[^1].ToJson().Replace("0p", "3p"));
        var cut = Domain.Action.FromJson("""{"id":"cut","kind":"riichi","tile":"3p","tsumogiri":true}""");
        var hand = Domain.Action.FromJson("""{"id":"hand","kind":"riichi","tile":"3p","tsumogiri":false}""");
        var legal = new LegalActions(ambiguous ? [cut, hand] : [cut], true, []);
        turn = new(Session, 3, turn.Sync, true, state, [draw], true, turn.Key!.DecisionId, legal, turn.Deadline);
        var trigger = new { type = "tsumo", actor = 0, pai = "3p" };
        matcher.Feed(Change(Draw, "event", trigger), turn, Now);
        var reply = Change(Change(Reply, "trigger", trigger), "action", new { type = "reach", pai = "3p" });
        Assert.Equal(ambiguous ? null : "cut", matcher.Feed(reply, turn, Now)?.Value.ActionId);
    }

    [Theory]
    [InlineData("no_discard")]
    [InlineData("same_id")]
    [InlineData("unresolved")]
    [InlineData("reset")]
    public void RepeatRequiresAllEvidence(string fault)
    {
        var tracker = new Tracker(Session, "synthetic", "east_only");
        TableSnapshot? turn = null;
        foreach (var row in Stream.Take(11))
        {
            if (row.Kind == RowKind.MjaiEvent) turn = tracker.Feed(row);
            if (row.Kind == RowKind.BotReaction && fault == "unresolved") matcher.Cancel();
            var reference = matcher.Feed(row, turn, Now);
            Assert.Equal(row.Seq == 4 && fault != "unresolved", reference != null);
        }
        if (fault == "reset") matcher.Reset();
        turn = tracker.Feed(Stream[11]);
        var events = turn.Prefix.ToArray();
        if (fault == "no_discard")
            events[1] = Event.FromJson(events[1].ToJson().Replace("\"actor\":0", "\"actor\":1"));
        turn = new(Session, turn.Sequence, turn.Sync, true, turn.State, events, true,
            fault == "same_id" ? First().Key!.DecisionId : turn.Key!.DecisionId, turn.Legal, turn.Deadline);
        Assert.Null(matcher.Feed(Stream[11], turn, Now));
        Assert.Null(matcher.Feed(Stream[13] with { Seq = 13 }, turn, Now));
    }
}
