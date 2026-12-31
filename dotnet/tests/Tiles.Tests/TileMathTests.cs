using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using MahjongCodex.Tiles;
using Xunit;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Tiles.Tests;

public class TileMathTests
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    private readonly TileMath math = new();

    private static ImmutableArray<Tile> Hand(string text) =>
        [.. text.Split(' ').SelectMany(g => g[..^1].Select(n => new Tile($"{n}{g[^1]}")))];

    private static object Project(Shanten s) => new
    {
        regular = s.Regular,
        chiitoitsu = s.Chiitoitsu == TileMath.Unavailable ? (int?)null : s.Chiitoitsu,
        kokushi = s.Kokushi == TileMath.Unavailable ? (int?)null : s.Kokushi,
        minimum = s.Minimum
    };

    [Theory]
    [InlineData("shanten.regular_red")]
    [InlineData("shanten.pairs")]
    [InlineData("shanten.orphans")]
    [InlineData("shanten.fifth_copy")]
    [InlineData("ukeire.red_quota")]
    [InlineData("ukeire.called_once")]
    public void ExactParityColdAndWarm(string id)
    {
        ITileMath port = math;
        var sample = Cases[id];
        var input = sample.Input;
        object Run()
        {
            if (sample.Module == "shanten")
            {
                var hand = input.GetProperty("hand").EnumerateArray().Select(t => new Tile(t.GetString()!));
                try { return Project(port.Calculate([.. hand], 0)); }
                catch (ContractException ex) { return new { error = ex.Code }; }
            }

            var state = State.FromJson(input.GetProperty("state").GetRawText());
            var result = port.Ukeire(state);
            return new
            {
                draws = TileMath.Draws(state, input.GetProperty("reds").Deserialize<int[]>()).Select(t => t.Code),
                visible = TileMath.VisibleCounts(state),
                ukeire = new
                {
                    shanten = Project(result.Shanten),
                    improvements = result.Improvements.Select(x => new object[] { x.Tile.Code, x.Unseen }),
                    total_unseen = result.Improvements.Sum(x => x.Unseen)
                }
            };
        }
        sample.AssertExpected(JsonSerializer.SerializeToElement(Run()));
        sample.AssertExpected(JsonSerializer.SerializeToElement(Run()));
    }

    [Theory]
    [InlineData("123456m 340p 678s 55z", -1)]
    [InlineData("1112223334445m", 0)]
    [InlineData("1111m 222p 333s 444z", 1)]
    [InlineData("123456789m 12344z", 1)]
    [InlineData("19m 19p 19s 1234567z", 8)]
    public void RegularAndPermutation(string text, int expected)
    {
        var result = math.Calculate(Hand(text), 0);
        Assert.Equal(expected, result.Regular);
        Assert.Equal(result, math.Calculate([.. Hand(text.Replace('0', '5')).Reverse()], 0));
    }

    [Fact]
    public void ClosedSpecialHands()
    {
        Assert.Equal(5, math.Calculate(Hand("1111m 2222p 3333s 44z"), 0).Chiitoitsu);
        Assert.Equal(-1, math.Calculate(Hand("19m 19p 19s 12345677z"), 0).Kokushi);
        var both = math.Calculate(Hand("11223344556677m"), 0);
        Assert.Equal((-1, -1), (both.Regular, both.Chiitoitsu));
        var orphans = math.Ukeire(Snapshot("19m 19p 19s 1234567z"));
        Assert.Equal(Hand("19m 19p 19s 1234567z").Select(t => (t, 3)), orphans.Improvements);
        Assert.Equal((new Tile("5p"), 3), Assert.Single(math.Ukeire(Snapshot("1144m 77p 11s 3366z 0p")).Improvements));
    }

    [Fact]
    public void ExhaustiveSingleSuitWithThreeFixedHonorMelds()
    {
        // Independent oracle: enumerate complete meld + pair targets and maximize overlap.
        var ranks = Enumerable.Range(0, 9).ToArray();
        var sets = ranks.Select(i => new[] { i, i, i })
            .Concat(Enumerable.Range(0, 7).Select(i => new[] { i, i + 1, i + 2 }));
        var targets = (from set in sets
                       from eye in ranks
                       where set.Count(i => i == eye) <= 2
                       select ranks.Select(i => set.Count(n => n == i) + (eye == i ? 2 : 0)).ToArray()).ToArray();
        int checkedHands = 0;
        var counts = new int[9];
        var tiles = Hand("123456789m");
        void Visit(int first, ImmutableArray<Tile> hand)
        {
            if (hand.Length >= 4)
            {
                int overlap = targets.Max(t => ranks.Sum(i => Math.Min(counts[i], t[i])));
                Assert.Equal(4 - overlap, math.Calculate(hand, 3).Regular);
                checkedHands++;
            }
            if (hand.Length == 5) return;
            for (int i = first; i < tiles.Length; i++)
            {
                if (counts[i] == 4) continue;
                counts[i]++;
                Visit(i, hand.Add(tiles[i]));
                counts[i]--;
            }
        }
        Visit(0, []);
        Assert.Equal(1773, checkedHands);
    }

    [Fact]
    public void SharedCacheHandlesConcurrentWinsAndWaits()
    {
        var tiles = Hand("123456789m 123456789p 123456789s 1234567z");
        var sets = tiles.Select(t => new[] { t, t, t })
            .Concat(Enumerable.Range(0, 27).Where(i => i % 9 < 7)
                .Select(i => tiles.Skip(i).Take(3).ToArray())).ToArray();
        var rng = new Random(1601);
        var wins = new List<ImmutableArray<Tile>>();
        while (wins.Count < 200)
        {
            var eye = tiles[rng.Next(tiles.Length)];
            var hand = Enumerable.Range(0, 4).SelectMany(_ => sets[rng.Next(sets.Length)])
                .Append(eye).Append(eye).ToImmutableArray();
            if (hand.GroupBy(t => t).All(g => g.Count() <= 4)) wins.Add(hand);
        }
        Parallel.ForEach(wins, new ParallelOptions { MaxDegreeOfParallelism = 4 }, hand =>
        {
            Assert.Equal(-1, math.Calculate(hand, 0).Regular);
            for (int i = 0; i < hand.Length; i++)
                Assert.Equal(0, math.Calculate(hand.RemoveAt(i), 0).Regular);
        });
    }

    private const string Wait = "123456m 345p 67s 55z";
    private static State Snapshot(string hand = Wait, string melds = "[[],[],[],[]]",
        string rivers = "[[],[],[],[]]", string? draw = null, int remaining = 30, int self = 0)
    {
        var data = JsonNode.Parse(Cases["ukeire.red_quota"].Input.GetProperty("state").GetRawText())!;
        data["hand"] = JsonSerializer.SerializeToNode(Hand(hand).Select(t => t.Code));
        data["melds"] = JsonNode.Parse(melds);
        data["discards"] = JsonNode.Parse(rivers);
        data["draw"] = draw;
        data["dora_indicators"] = new JsonArray();
        data["remaining"] = remaining;
        data["history_complete"] = false;
        data["self"] = self;
        return State.FromJson(data.ToJsonString());
    }

    [Fact]
    public void FixedCopiesChangeTheTargetEvenOnWarmCache()
    {
        static State FourGroups(int start)
        {
            var groups = Enumerable.Range(start, 4).Select(i =>
                new { kind = "pon", target = 0, tile = $"{i}z", consumed = new[] { $"{i}z", $"{i}z" } });
            return Snapshot("1z", $"[[],[],{JsonSerializer.Serialize(groups)},[]]", self: 2);
        }
        var free = FourGroups(2);
        var blocked = FourGroups(1);
        Assert.Equal(0, math.Calculate(Hand("1z"), 4).Minimum);
        Assert.Equal(-1, math.Calculate(Hand("05s"), 4).Minimum);
        Assert.Equal((new Tile("1z"), 3), Assert.Single(math.Ukeire(free).Improvements));
        Assert.Equal(new Shanten(1, TileMath.Unavailable, TileMath.Unavailable), math.Calculate(blocked));
        var result = math.Ukeire(blocked);
        Assert.Equal(Hand("123456789m 123456789p 123456789s 567z").Select(t => (t, 4)), result.Improvements);
        Assert.DoesNotContain(result.Improvements, x => x.Tile.Code == "1z");
        Assert.Equal(0, math.Calculate(free).Minimum);
    }

    [Fact]
    public void AllKansExhaustWaits()
    {
        var state = Snapshot("456m 345p 67s 55z", """
            [[{"kind":"ankan","consumed":["1z","1z","1z","1z"]}],
             [{"kind":"kakan","target":3,"tile":"5s","consumed":["0s","5s","5s"]}],
             [{"kind":"daiminkan","target":0,"tile":"8s","consumed":["8s","8s","8s"]}],[]]
            """, """[[{"tile":"8s","called_by":2}],[],[],[{"tile":"0s","called_by":1}]]""");
        var result = math.Ukeire(state);
        Assert.Equal(22, TileMath.VisibleCounts(state).Values.Sum());
        Assert.Equal(0, result.Shanten.Minimum);
        Assert.Equal(TileMath.Unavailable, result.Shanten.Kokushi);
        Assert.Empty(result.Improvements);
    }

    [Fact]
    public void ChiAndPonCountCalledTileOnce()
    {
        var state = Snapshot("456m 345p 67s 55z", """
            [[{"kind":"chi","target":3,"tile":"0s","consumed":["3s","4s"]}],
             [{"kind":"pon","target":2,"tile":"8s","consumed":["8s","8s"]}],[],[]]
            """, """[[],[],[{"tile":"8s","called_by":1}],[{"tile":"0s","called_by":0},"5s"]]""");
        Assert.Equal(new[] { (new Tile("5s"), 2), (new Tile("8s"), 1) }, math.Ukeire(state).Improvements);
    }

    [Fact]
    public void VisibilityChangesWithoutChangingShape()
    {
        var state = Snapshot(remaining: 0, rivers: """[["5s"],[],["8s"],[]]""");
        var data = JsonNode.Parse(state.ToJson())!;
        data["dora_indicators"] = JsonNode.Parse("""["0s",null]""");
        var changed = State.FromJson(data.ToJsonString());
        Assert.Equal(8, math.Ukeire(Snapshot()).Improvements.Sum(x => x.Unseen));
        Assert.Equal(new[] { (new Tile("5s"), 2), (new Tile("8s"), 3) }, math.Ukeire(changed).Improvements);
        Assert.Empty(TileMath.Draws(changed));
        Assert.Equal("red_quota_conflict", Assert.Throws<ContractException>(() => TileMath.Draws(changed, [0,0,0])).Code);
        Assert.Equal("red_quota", Assert.Throws<ContractException>(() => TileMath.Draws(state, [1,5,1])).Code);
        Assert.Contains(new Tile("0s"), TileMath.Draws(Snapshot()));
    }

    [Fact]
    public void DiscardsPreserveInventoryAndIdentity()
    {
        var state = Snapshot(Wait + " 0m", draw: "0m");
        var actions = new[]
        {
            Action.FromJson("""{"id":"red","kind":"discard","tile":"0m","tsumogiri":true}"""),
            Action.FromJson("""{"id":"plain","kind":"discard","tile":"5m","tsumogiri":false}"""),
            Action.FromJson("""{"id":"r","kind":"riichi","tile":"5m","tsumogiri":false}"""),
            Action.FromJson("""{"id":"s","kind":"discard","tile":"6s","tsumogiri":false}"""),
            Action.FromJson("""{"id":"p","kind":"pass"}""")
        };
        var results = math.ForDiscards(state, actions);
        Assert.Equal(4, results.Count);
        Assert.Same(results["red"], results["plain"]);
        Assert.Same(results["red"], results["r"]);
        Assert.Contains((new Tile("6s"), 3), results["s"].Improvements);
        Assert.Equal(2, TileMath.VisibleCounts(state)["5m"]);
        Assert.Equal("duplicate_action_id", Assert.Throws<ContractException>(() =>
            math.ForDiscards(state, [actions[0], actions[0]])).Code);
        Assert.Equal("hand_size", Assert.Throws<ContractException>(() => math.Ukeire(state)).Code);
        Assert.Equal("pre_draw_required", Assert.Throws<ContractException>(() => TileMath.Draws(state)).Code);
    }

    [Fact]
    public void UnknownHandAndInvalidSize()
    {
        var data = JsonNode.Parse(Snapshot().ToJson())!;
        data["hand"]![0] = null;
        var state = State.FromJson(data.ToJsonString());
        Assert.Equal(12, TileMath.VisibleCounts(state).Values.Sum());
        Assert.Equal("unknown_hand", Assert.Throws<ContractException>(() => math.Ukeire(state)).Code);
        Assert.Equal("hand_size", Assert.Throws<ContractException>(() => math.Calculate(Hand(Wait), 1)).Code);
    }
}
