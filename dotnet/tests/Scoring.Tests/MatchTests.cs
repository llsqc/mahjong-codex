using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.Scoring.Tests;

public class MatchTests
{
    private static readonly MatchRules Room = new(30000, 4, "negative", true, "tenpai", true,
        true, false, true, true, "leader", [2, 3, 0, 1]);
    private static readonly Outcome Ready = new("draw", DealerTenpai: true);
    private static readonly Outcome Rotate = new("draw", DealerTenpai: false);

    private static State Table(string format = "hanchan", int index = 7, int[]? scores = null, int sticks = 0)
    {
        var data = JsonNode.Parse(ParityTests.Cases["rules.east_four_hanchan"].Input.GetProperty("state").GetRawText())!;
        data["match_format"] = format;
        data["round_wind"] = "ESWN"[index / 4].ToString();
        data["round_number"] = index % 4 + 1;
        data["dealer"] = index % 4;
        data["honba"] = 2;
        data["sticks"] = sticks;
        data["scores"] = JsonSerializer.SerializeToNode(scores ?? [20000, 25000, 25000, 30000]);
        return State.FromJson(data.ToJsonString());
    }

    [Theory]
    [InlineData("east_only", 8)]
    [InlineData("hanchan", 12)]
    public void WholeSchedule(string format, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var s = Table(format, i, [24000, 25000, 25000, 25000], 1);
            foreach (var result in new Outcome[] { new("win", i % 4), new("win", (i + 1) % 4), Ready, Rotate, new("abort") })
            {
                var step = Match.Resolve(s, result, Room);
                Assert.Equal(100000, step.Scores!.Value.Sum() + step.Sticks * 1000);
                if (i == count - 1)
                {
                    Assert.Equal("extension_limit", step.Reason);
                    Assert.Null(step.NextHand);
                    continue;
                }
                bool repeat = result.Kind == "abort" || result == Ready || result.Winner == i % 4;
                int n = repeat ? i : i + 1;
                Assert.Equal(repeat ? "repeat" : n >= count - 4 ? "extend" : "advance", step.Action);
                Assert.Equal(new NextHand("ESW"[n / 4].ToString(), n % 4 + 1, n % 4,
                    repeat || result == Rotate ? 3 : 0), step.NextHand);
            }
        }
        var early = Table(format, count - 4);
        Assert.Equal("target", Match.Resolve(early, Ready, Room).Reason);
        Assert.Equal("repeat", Match.Resolve(early, Ready, Room with { SuddenDeath = false }).Action);
        Assert.Equal("outside_schedule", Match.Resolve(Table(format, count), Ready, Room).Reason);
        var last = Table(format, count - 5, [25000, 25000, 25000, 25000]);
        Assert.Equal("no_extension", Match.Resolve(last, Rotate, Room with { ExtraRounds = 0 }).Reason);
        Assert.Equal("repeat", Match.Resolve(Table(format, count - 1), Ready,
            Room with { HardCap = false, SuddenDeath = false }).Action);
    }

    [Fact]
    public void DealerStopTieAndPot()
    {
        var win = new Outcome("win", 3);
        var s = Table(scores: [30000, 20000, 20000, 30000]);
        Assert.Equal("dealer_stop", Match.Resolve(s, win, Room).Reason);
        Assert.Equal("repeat", Match.Resolve(s, win, Room with { TieOrder = [0, 1, 2, 3] }).Action);
        Assert.Equal("repeat", Match.Resolve(s, win, Room with { WinStop = false }).Action);
        Assert.Equal("repeat", Match.Resolve(s, Ready, Room).Action);
        Assert.Equal("dealer_stop", Match.Resolve(s, Ready, Room with { DrawStop = true }).Reason);
        var tied = Table(scores: [30000, 20000, 30000, 18000], sticks: 2);
        var step = Match.Resolve(tied, Rotate, Room);
        Assert.Equal([2, 0, 1, 3], step.Ranking!.Value.ToArray());
        Assert.Equal(32000, step.Scores!.Value[2]);
        Assert.Equal(0, step.Sticks);
        Assert.Equal(2, Match.Resolve(tied, Rotate, Room with { FinalPot = "unclaimed" }).Sticks);
        var close = Table(scores: [29000, 25000, 25000, 20000], sticks: 1);
        Assert.Equal("target", Match.Resolve(close, new("win", 0), Room).Reason);
        Assert.Equal("extend", Match.Resolve(close, Rotate, Room).Action);
    }

    [Fact]
    public void BustAndInvalid()
    {
        var zero = Table(index: 0, scores: [50000, 0, 25000, 25000]);
        var negative = Table(index: 0, scores: [50100, -100, 25000, 25000]);
        Assert.Equal("repeat", Match.Resolve(zero, Ready, Room).Action);
        Assert.Equal("bust", Match.Resolve(zero, Ready, Room with { Bust = "nonpositive" }).Reason);
        Assert.Equal("bust", Match.Resolve(negative, Ready, Room).Reason);
        Assert.Equal("repeat", Match.Resolve(negative, Ready, Room with { Bust = "off" }).Action);
        foreach (var room in new MatchRules?[] { null, Room with { Target = null }, Room with { TieOrder = [0, 1, 1, 3] },
            Room with { ExtraRounds = 9 }, Room with { HardCap = null } })
            Assert.Equal(new Transition("unknown", "rules"), Match.Resolve(zero, Ready, room));
        foreach (var outcome in new Outcome?[] { null, new("draw"), new("win", 4), new("abort", 0), new("?") })
            Assert.Equal(new Transition("unknown", "outcome"), Match.Resolve(zero, outcome, Room));
    }
}
