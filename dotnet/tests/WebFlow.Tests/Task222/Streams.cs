using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Scoring;
using MahjongCodex.WebMatch;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task222;

public partial class Special
{
    [Theory]
    [InlineData("east_only", "repeat")]
    [InlineData("hanchan", "repeat")]
    [InlineData("east_only", "pon_after_reach")]
    [InlineData("hanchan", "pon_after_reach")]
    public void RawBinding(string format, string name)
    {
        var stream = Read("TASK-222/streams.json").EnumerateArray().Single(c =>
            c.GetProperty("format").GetString() == format && c.GetProperty("name").GetString() == name);
        var tracker = new Tracker(Session, "raw", format);
        var matcher = new Matcher();
        TableSnapshot? turn = null;
        List<int> accepted = [];
        HashSet<DecisionKey> keys = [];
        int seq = 0;
        foreach (var data in stream.GetProperty("rows").EnumerateArray())
        {
            var kind = data.GetProperty("kind").GetString() == "mjai_event" ? RowKind.MjaiEvent : RowKind.BotReaction;
            var row = new WebRow(kind, 1, ++seq, Now, true, data);
            if (kind == RowKind.MjaiEvent) turn = tracker.Feed(row);
            var bound = matcher.Feed(row, turn, Now);
            if (bound == null) continue;
            accepted.Add(seq);
            Assert.True(keys.Add(bound.Key));
            Assert.Equal(turn!.Key, bound.Key);
            var move = turn.Legal!.Actions.Single(a => a.Id == bound.Value.ActionId).Move;
            Assert.Equal("discard", move.Kind);
            Assert.Equal(name == "repeat", move.Tsumogiri);
            Assert.Equal(name == "repeat" ? "5m" : "0m", move.Tile!.Code);
            if (name == "pon_after_reach")
            {
                var state = turn.State!;
                Assert.Equal(0, Assert.Single(state.Discards[3]).CalledBy);
                Assert.True(state.Riichi!.Value[3]);
                Assert.Equal(24000, state.Scores[3]);
                Assert.Equal(1, state.Sticks);
            }
        }
        Assert.Equal(stream.GetProperty("accepted").Deserialize<int[]>(), accepted);
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public void LockedDiscardAndRobbedKan(string format)
    {
        foreach (var name in new[] { "riichi", "ron" })
        {
            var tracker = new Tracker(Session, "follow", format);
            int index = 0;
            TableSnapshot Feed(object item) => tracker.Feed(EventRow(++index, JsonSerializer.SerializeToElement(item)));
            var c = Find("windows", format, name);
            foreach (var e in c.GetProperty("events").EnumerateArray()) Feed(e);
            if (name == "ron")
            {
                var won = Feed(c.GetProperty("reply"));
                Assert.Equal("ron", won.Prefix[^1].Kind);
                Assert.Null(won.Key);
                Feed(new { type = "end_kyoku" });
                Assert.True(tracker.Prefix!.Ended);
                continue;
            }
            Feed(new { type = "reach", actor = 0 });
            var cut = Feed(new { type = "dahai", actor = 0, pai = "5mr", tsumogiri = true });
            Assert.Equal("riichi", cut.Prefix[^1].Kind);
            Assert.Equal("0m", Assert.Single(cut.State!.Discards[0]).Tile.Code);
            var locked = Feed(new { type = "reach_accepted", actor = 0 });
            Assert.True(locked.State!.Riichi!.Value[0]);
            for (int actor = 1; actor <= 3; actor++)
            {
                Feed(new { type = "tsumo", actor, pai = "?" });
                Feed(new { type = "dahai", actor, pai = "9s", tsumogiri = true });
            }
            Assert.Null(Feed(new { type = "tsumo", actor = 0, pai = "C" }).Key);
            Assert.Throws<ContractException>(() => Feed(new { type = "dahai", actor = 0, pai = "P", tsumogiri = false }));
            Assert.Null(tracker.Prefix);
        }
    }

    [Theory]
    [InlineData("east_only", "east-extra", "S")]
    [InlineData("hanchan", "south-extra", "W")]
    public void TargetAndHardLimit(string format, string name, string extra)
    {
        var data = JsonNode.Parse(Find("casebook", format, name).GetProperty("state").GetRawText())!;
        Transition Resolve(int top, int winner = 0)
        {
            data["scores"] = JsonSerializer.SerializeToNode(new[] { top, 50000 - top, 25000, 25000 });
            return Match.Resolve(State.FromJson(data.ToJsonString()), new("win", winner), Room);
        }
        Assert.Equal("extend", Resolve(29900).Action);
        Assert.Equal("target", Resolve(30000).Reason);
        data["round_wind"] = extra;
        Assert.Equal("extension_limit", Resolve(29900, 3).Reason);
        data["round_wind"] = extra == "S" ? "W" : "N";
        Assert.Equal("outside_schedule", Resolve(29900).Reason);
    }
}
