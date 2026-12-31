using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;
using static MahjongCodex.Scoring.Tests.ScoreTests;

namespace MahjongCodex.Scoring.Tests;

public class ActionTests
{
    private readonly Rules rules = new();
    private static readonly ActionWindow Ron = new("discard", 1, new("6m"), ["ron", "pass"]);

    private static State Board(string sample = "clear", params (string Key, object? Value)[] changes)
    {
        var node = JsonNode.Parse(ParityTests.Cases["actions." + sample].Input.GetProperty("state").GetRawText())!;
        foreach (var (key, value) in changes) node[key] = JsonSerializer.SerializeToNode(value);
        return State.FromJson(node.ToJsonString());
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public void BothSourcesAfterPon(string format)
    {
        var sample = ParityTests.Cases["sources.pon_" + format];
        foreach (var name in new[] { "SteamVision", "AkagiLog" })
        {
            var expected = sample.Expected.GetProperty(name);
            var s = State.FromJson(expected.GetProperty("state").GetRawText());
            var legal = rules.Enumerate(s, new("after_call", null, null, []), []);
            Assert.True(legal.Complete);
            ParityAssert.Equal(sample.Id, expected.GetProperty("actions"),
                JsonSerializer.SerializeToElement(legal.Actions.Select(a => a.Json)));
        }
    }

    [Theory]
    [InlineData("strict", "1m2345678p")]
    [InlineData("same", "105m2345678p")]
    [InlineData("off", "1025m2345678p")]
    public void Kuikae(string policy, string expected)
    {
        var group = new { kind = "chi", target = 3, tile = "2m", consumed = ParseTiles("34m") };
        var s = Board("clear", ("hand", ParseTiles("2051m2345678p")), ("melds", new object[][] { [group], [], [], [] }),
            ("discards", new object[][] { [], [], [], [new { tile = "2m", called_by = 0 }] }));
        var legal = new Rules(new("web", policy, "waits")).Enumerate(s, new("after_call", null, null, []), []);
        Assert.True(legal.Complete);
        Assert.Equal(ParseTiles(expected).Order(StringComparer.Ordinal), legal.Actions.Select(a => a.Move.Tile!.Code));
    }

    [Fact]
    public void ChiDirectionAndRed()
    {
        var s = Board("calls_red", ("discards", new string[][] { [], [], [], ["4m"] }));
        var w = new ActionWindow("discard", 3, new("4m"), ["chi", "pass"]);
        var legal = rules.Enumerate(s, w, []);
        Assert.True(legal.Complete);
        Assert.Equal(["0m3m", "0m6m", "3m5m", "5m6m", ""],
            legal.Actions.Select(a => string.Concat(a.Move.Consumed.Select(t => t.Code))));
        s = Board("calls_red", ("discards", new string[][] { [], ["5m"], [], [] }));
        legal = rules.Enumerate(s, new("discard", 1, new("5m"), ["pon", "daiminkan", "pass"]), []);
        Assert.True(legal.Complete);
        Assert.Equal(["pon", "pon", "daiminkan", "pass"], legal.Actions.Select(a => a.Kind));
    }

    [Fact]
    public void PermutationAndNoYaku()
    {
        var original = Board("calls_red");
        var reversed = Board("calls_red", ("hand", original.Hand.Reverse().Select(t => t!.Code)));
        var call = new ActionWindow("discard", 3, new("5m"), ["pon", "chi", "daiminkan", "pass"]);
        Assert.Equal(rules.Enumerate(original, call, []).Actions.Select(a => a.ToJson()),
            rules.Enumerate(reversed, call, []).Actions.Select(a => a.ToJson()));
        var s = Board("clear", ("hand", ParseTiles("13406m23455p678s")), ("dora_indicators", new[] { "4m" }),
            ("discards", new string[][] { [], ["2m"], [], [] }));
        var window = Ron with { Tile = new("2m"), Buttons = [] };
        var result = rules.Enumerate(s, window, []);
        Assert.Empty(result.Actions);
        Assert.Equal(["no_decision"], result.Reasons.ToArray());
        var last = rules.Inspect(s, window with { Buttons = ["ron", "pass"] }, PassedWin.Clear, new(Last: true));
        Assert.True(last.Legal.Complete);
        var self = Board("win");
        var options = rules.Enumerate(self, new("draw", null, null, ["riichi", "tsumo"]), []);
        var values = new MahjongCodex.Tiles.TileMath().ForDiscards(self, options.Actions);
        Assert.Equal(options.Actions.Where(a => a.Kind != "tsumo").Select(a => a.Id).Order(), values.Keys.Order());
    }

    [Fact]
    public void FourKansAndEmptyWall()
    {
        var groups = ParseTiles("1236z").Select(t => new { kind = "ankan", consumed = Enumerable.Repeat(t, 4) }).ToArray();
        var s = Board("calls_red", ("melds", new object[][] { [], groups, [], [] }));
        var w = new ActionWindow("discard", 3, new("5m"), ["pon", "chi", "pass"]);
        var legal = rules.Enumerate(s, w, []);
        Assert.True(legal.Complete);
        Assert.DoesNotContain(legal.Actions, a => a.Kind == "daiminkan");
        Assert.Empty(rules.Enumerate(Board("calls_red", ("remaining", 0)), w, []).Actions);
        Assert.Empty(rules.Enumerate(Board("calls_red", ("riichi", new[] { true, false, false, false })), w, []).Actions);
    }

    [Theory]
    [InlineData(1000, 4, true)]
    [InlineData(999, 4, false)]
    [InlineData(1000, 3, false)]
    public void Declaration(int score, int remaining, bool allowed)
    {
        var s = Board("win", ("draw", "5m"), ("hand", ParseTiles("123m123p123s77z455m")),
            ("scores", new[] { score, 25000, 25000, 25000 }), ("remaining", remaining));
        var legal = rules.Enumerate(s, new("draw", null, null, allowed ? ["riichi"] : []), []);
        Assert.True(legal.Complete);
        foreach (string kind in new[] { "riichi", "discard" })
        {
            bool[] expected = kind == "riichi" && !allowed ? [] : [true, false];
            Assert.Equal(expected, legal.Actions.Where(a => a.Kind == kind && a.Move.Tile?.Code == "5m")
                .Select(a => a.Move.Tsumogiri!.Value));
        }
    }

    [Fact]
    public void AddedAndLockedKan()
    {
        var pon = new { kind = "pon", target = 2, tile = "5m", consumed = ParseTiles("55m") };
        var s = Board("win", ("draw", "0m"), ("hand", ParseTiles("0m123456789p1z")),
            ("melds", new object[][] { [pon], [], [], [] }),
            ("discards", new object[][] { [], [], [new { tile = "5m", called_by = 0 }], [] }));
        var legal = rules.Enumerate(s, new("draw", null, null, ["kakan"]), []);
        Assert.True(legal.Complete);
        var kakan = legal.Actions[^1].Move;
        Assert.Equal("0m", kakan.Tile!.Code);
        Assert.Equal(ParseTiles("555m"), kakan.Consumed.Select(t => t.Code));
        bool[] locked = [true, false, false, false];
        s = Board("win", ("hand", ParseTiles("555p123m123s77z45m0p")), ("draw", "0p"), ("riichi", locked));
        legal = rules.Enumerate(s, new("draw", null, null, ["ankan"]), []);
        Assert.True(legal.Complete);
        Assert.Equal(["discard", "ankan"], legal.Actions.Select(a => a.Kind));
        Assert.Equal(ParseTiles("0555p"), legal.Actions[^1].Move.Consumed.Select(t => t.Code));
        var off = new Rules(new("web", "strict", "off")).Enumerate(s, new("draw", null, null, []), []);
        Assert.True(off.Complete);
        Assert.True(Assert.Single(off.Actions).Move.Tsumogiri);
        s = Board("win", ("hand", ParseTiles("11123m456p123s77z1m")), ("draw", "1m"), ("riichi", locked));
        legal = rules.Enumerate(s, new("draw", null, null, ["tsumo"]), []);
        Assert.True(legal.Complete);
        Assert.Equal(["discard", "tsumo"], legal.Actions.Select(a => a.Kind));
    }

    [Fact]
    public void RiverAndCalledRed()
    {
        var s = Board("clear", ("discards", new string[][] { ["3m"], ["6m"], [], [] }));
        var result = rules.Inspect(s, Ron, PassedWin.Clear, new());
        Assert.True(result.RiverFuriten);
        Assert.Empty(result.Legal.Actions);
        var pon = new { kind = "pon", target = 0, tile = "0m", consumed = ParseTiles("55m") };
        s = Board("clear", ("hand", ParseTiles("123m123p123s77z34m")), ("melds", new object[][] { [], [pon], [], [] }),
            ("discards", new object[][] { [new { tile = "0m", called_by = 1 }], [], [], ["2m"] }));
        result = rules.Inspect(s, new("discard", 3, new("2m"), ["chi", "pass"]), PassedWin.Clear, new());
        Assert.True(result.RiverFuriten);
        Assert.True(result.Legal.Complete);
        Assert.Equal(["chi", "chi", "pass"], result.Legal.Actions.Select(a => a.Kind));
        Assert.Equal(["1m3m", "3m4m", ""], result.Legal.Actions.Select(a =>
            string.Concat(a.Move.Consumed.Select(t => t.Code))));
    }

    [Fact]
    public void PassedAndUnknown()
    {
        var temp = PassedWin.Clear.Decline(true, false);
        Assert.Equal(PassedWin.Temporary, temp.Decline(false, false));
        Assert.Equal(PassedWin.Clear, temp.OwnDraw(false));
        Assert.Equal(PassedWin.Riichi, temp.Decline(true, true).OwnDraw(true));
        Assert.Equal(PassedWin.Unknown, temp.Decline(null, true).OwnDraw(true));
        Assert.Contains("passed_conflict", rules.Inspect(Board(), Ron, PassedWin.Riichi, new()).Legal.Reasons);
        Assert.Contains("passed_unknown", rules.Inspect(Board(), Ron, PassedWin.Unknown, new()).Legal.Reasons);
        var uncertain = rules.Inspect(Board(), Ron, PassedWin.Clear, null).Legal;
        Assert.Equal("pass", Assert.Single(uncertain.Actions).Kind);
        Assert.Contains("win_unknown", uncertain.Reasons);
        Assert.Contains("buttons", rules.Enumerate(Board("win"), new("draw", null, null, default), []).Reasons);
        Assert.Contains("hand_or_window", rules.Enumerate(Board(), Ron with { Tile = new("1p") }, []).Reasons);
        foreach (var (field, value, reason) in new (string, object?, string)[] {
            ("history_complete", false, "history"), ("remaining", null, "remaining"),
            ("rule_profile", "other", "rules"), ("riichi", null, "riichi"), ("hand", new string?[13], "hand_or_window") })
            Assert.Contains(reason, rules.Enumerate(Board("clear", (field, value)), Ron, []).Reasons);
    }

    private static Event Step(int seq, int actor, string kind, object payload) =>
        Event.FromJson(JsonSerializer.Serialize(new { match_id = "m", hand_id = "h", seq, actor, kind, payload }));

    [Fact]
    public void PrefixFuritenAndFirstDraw()
    {
        var missed = Step(1, 3, "discard", new { tile = "3m", tsumogiri = false });
        var pass = Step(2, 0, "pass", new { });
        var now = Step(3, 1, "discard", new { tile = "6m", tsumogiri = true });
        var s = Board("clear", ("discards", new string[][] { [], ["6m"], [], ["3m"] }));
        var legal = rules.Enumerate(s, Ron with { Buttons = [] }, [missed, pass, now]);
        Assert.Equal(["no_decision"], legal.Reasons.ToArray());
        Assert.Empty(legal.Actions);
        var draw = Step(2, 0, "draw", new { tile = "9m" });
        var discard = Step(3, 0, "discard", new { tile = "9m", tsumogiri = true });
        now = Step(4, 1, "discard", new { tile = "6m", tsumogiri = true });
        string[][] rivers = [["9m"], ["6m"], [], ["3m"]];
        s = Board("clear", ("discards", rivers));
        legal = rules.Enumerate(s, Ron, [missed, draw, discard, now]);
        Assert.True(legal.Complete);
        s = Board("clear", ("discards", rivers), ("riichi", new[] { true, false, false, false }));
        Assert.Empty(rules.Enumerate(s, Ron, [missed, draw, discard, now]).Actions);
        Assert.Throws<ContractException>(() => rules.Enumerate(s, Ron, [missed, now]));
        Assert.Contains("hand_or_window", rules.Enumerate(s, Ron, [missed]).Reasons);
        s = Board("win");
        var first = Step(1, 0, "draw", new { tile = "6m" });
        var win = rules.Enumerate(s, new("draw", null, null, ["riichi", "tsumo"]), [first]);
        Assert.True(win.Complete);
        Assert.Equal(1, rules.Evaluate(s, win.Actions[^1], [first])!.Yakuman);
    }

    [Fact]
    public void Robbing()
    {
        var group = new { kind = "kakan", target = 2, tile = "6m", consumed = ParseTiles("666m") };
        var s = Board("clear", ("melds", new object[][] { [], [group], [], [] }),
            ("discards", new object[][] { [], [], [new { tile = "6m", called_by = 1 }], [] }));
        var w = Ron with { Phase = "kakan" };
        Assert.True(rules.Inspect(s, w, PassedWin.Clear, new(KanWin: true)).Legal.Complete);
        var added = Step(1, 1, "kakan", new { tile = "6m", consumed = ParseTiles("666m") });
        Assert.True(rules.Enumerate(s, w, [added]).Complete);
        Assert.Contains("win_unknown", rules.Inspect(s, w, PassedWin.Clear, new()).Legal.Reasons);
        var kan = new { kind = "ankan", consumed = ParseTiles("9999m") };
        w = Ron with { Phase = "ankan", Tile = new("9m") };
        foreach (var (hand, allowed) in new[] { ("11m19p19s1234567z", true), ("123m123p123s77z78m", false) })
        {
            s = Board("clear", ("hand", ParseTiles(hand)), ("melds", new object[][] { [], [kan], [], [] }));
            var legal = rules.Inspect(s, w, PassedWin.Clear, new(KanWin: true)).Legal;
            Assert.Equal(allowed, legal.Complete);
            Assert.Equal(allowed, legal.Actions.Any(a => a.Kind == "ron"));
        }
    }
}
