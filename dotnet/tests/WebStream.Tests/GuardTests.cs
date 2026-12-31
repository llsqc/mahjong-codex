using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.WebStream.Tests;

public class GuardTests
{
    [Fact]
    public void AllFrozenGuardCases()
    {
        var cases = Fixtures.Load().Values.Where(c => c.Module == "guard").ToArray();
        Assert.Equal(4, cases.Length);
        foreach (var sample in cases)
        {
            ISyncGuard guard = new Guard();
            var clock = new ManualClock();
            var output = new List<object>();
            int i = 0;
            foreach (var raw in sample.Input.GetProperty("rows").EnumerateArray())
            {
                clock.AdvanceTo(TimeSpan.FromSeconds(sample.Input.GetProperty("now")[i++].GetDouble()));
                RowKind kind = raw.GetProperty("kind").GetString() switch
                {
                    "reset" => RowKind.Reset, "bot_reaction" => RowKind.BotReaction,
                    "mjai_event" => RowKind.MjaiEvent, _ => throw new FormatException()
                };
                var row = new WebRow(kind, raw.GetProperty("epoch").GetInt64(), raw.GetProperty("seq").GetInt64(),
                    TimeSpan.FromSeconds(raw.GetProperty("seen").GetDouble()), raw.GetProperty("live").GetBoolean(),
                    raw.GetProperty("data"));
                var result = guard.Feed(row, clock.Now);
                output.Add(new { op = result.Operation.ToString().ToLowerInvariant(), allow = result.Allow, reason = result.Reason });
            }
            sample.AssertExpected(JsonSerializer.SerializeToElement(output));
        }
    }

    private readonly Guard guard = new();
    private static WebRow Event(long seq, string type, long stamp = 1, int id = 0) =>
        new(RowKind.MjaiEvent, 1, seq, default, true, JsonSerializer.SerializeToElement(
            new { kind = "mjai_event", ts_ms = stamp, @event = new { type, id } }));

    private void Start(int seq = 1)
    {
        Assert.Equal("boundary", guard.Feed(Event(seq, "start_game"), default).Reason);
        Assert.Equal("boundary", guard.Feed(Event(seq + 1, "start_kyoku"), default).Reason);
    }

    [Fact]
    public void DesyncRetainsCursorAndUnappliedEvidence()
    {
        var draw = Event(1, "tsumo");
        Assert.Equal("unsynced", guard.Feed(draw, default).Reason);
        Start(2);
        Assert.Equal("replay", guard.Feed(draw with { Seq = 4 }, default).Reason);
        guard.Desync();
        Assert.Equal("old_seq", guard.Feed(draw, default).Reason);
        Start(5);
        Assert.Equal("replay", guard.Feed(draw with { Seq = 7 }, default).Reason);
        Assert.True(guard.Feed(Event(8, "tsumo", 2), default).Allow);
        guard.Reset();
        Start();
        Assert.True(guard.Feed(draw with { Seq = 3 }, default).Allow);
    }

    [Fact]
    public void ReorderedTriggerAndChangedLatencyStillDuplicate()
    {
        Start();
        WebRow Reaction(int seq, object trigger) => new(RowKind.BotReaction, 1, seq, default, true,
            JsonSerializer.SerializeToElement(new { kind = "bot_reaction", ts_ms = 5, actor_id = 0,
                trigger, action = new { type = "none" }, reaction_ms = seq }));
        Assert.True(guard.Feed(Reaction(3, new { type = "tsumo", actor = 0 }), default).Allow);
        Assert.Equal("duplicate", guard.Feed(Reaction(4, new { actor = 0, type = "tsumo" }), default).Reason);
        Assert.True(guard.Feed(Event(5, "tsumo"), default).Allow);
        guard.Feed(Event(6, "end_kyoku"), default);
        Assert.Equal("no_hand", guard.Feed(Reaction(7, new { type = "reach" }), default).Reason);
        Assert.Equal("missing_hand", guard.Feed(Event(8, "reach"), default).Reason);
    }

    [Fact]
    public void ClockAndHistoryNeverRollBack()
    {
        Start();
        Assert.True(guard.Feed(Event(3, "tsumo"), TimeSpan.FromMilliseconds(4999)).Allow);
        Assert.Equal("expired", guard.Feed(Event(4, "tsumo", long.MaxValue), TimeSpan.FromSeconds(5)).Reason);
        guard.Desync();
        Assert.Equal("clock", guard.Feed(Event(5, "start_game"), default).Reason);
        guard.Reset();
        Start();
        Assert.Equal("history_after_live", guard.Feed(Event(3, "reach") with { Live = false }, default).Reason);
        Assert.Equal("invalid_time", guard.Feed(Event(4, "reach") with { Seen = TimeSpan.MaxValue }, default).Reason);
    }

    [Fact]
    public void MissingResetAndStaleEpoch()
    {
        Start();
        Assert.Equal("gap", guard.Feed(Event(1, "start_game") with { Epoch = 2 }, default).Reason);
        Assert.Equal("old_epoch", guard.Feed(Event(88, "end_game"), default).Reason);
        Assert.Equal("unsynced", guard.Feed(Event(2, "tsumo") with { Epoch = 2 }, default).Reason);
    }

    [Theory]
    [InlineData("start_game", "unexpected_start")]
    [InlineData("start_kyoku", "unexpected_hand")]
    public void RejectNestedBoundaries(string type, string reason)
    {
        Start();
        Assert.Equal(new GuardResult(GuardOperation.Reset, false, reason), guard.Feed(Event(3, type, 2), default));
    }

    [Fact]
    public void BadEnvelopeHasOnlyShortCode()
    {
        var row = Event(1, "start_game");
        foreach (var bad in new[] { row with { Seq = 0 }, row with { Epoch = -1 }, row with { Data = default },
            row with { Kind = RowKind.BotReaction }, Event(1, "start_game", 1, 4), Event(1, "reach", -1) })
        {
            guard.Reset();
            Assert.Equal(new GuardResult(GuardOperation.Reset, false, "invalid"), guard.Feed(bad, default));
        }
    }

    [Fact]
    public void CapacityDoesNotEvict()
    {
        Start();
        for (int i = 3; i <= 100000; ++i)
            Assert.True(guard.Feed(Event(i, "tsumo", i), default).Allow);
        Assert.Equal("capacity", guard.Feed(Event(100001, "tsumo", 100001), default).Reason);
        Start(100002);
        Assert.Equal("replay", guard.Feed(Event(100004, "tsumo", 3), default).Reason);
    }
}
