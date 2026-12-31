using System.Text.Json;
using System.Text.RegularExpressions;
using MahjongCodex.Domain;
using MahjongCodex.Tiles;
using Xunit;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Scoring.Tests;

public class ScoreTests
{
    private const string Pinfu = "123456m23455p678s";
    internal static string[] ParseTiles(string text) => Regex.Matches(text, @"(\d+)([mpsz])")
        .SelectMany(m => m.Groups[1].Value.Select(r => r + m.Groups[2].Value)).ToArray();

    private static (State State, Action Win) Case(string text, string tile, bool tsumo = false, int dealer = 0,
        string calls = "", string indicators = "7z", bool ready = false, int honba = 0, int sticks = 0)
    {
        var hand = ParseTiles(text).ToList();
        if (!tsumo) Assert.True(hand.Remove(tile));
        var groups = calls.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(entry =>
        {
            var parts = entry.Split('/');
            var tiles = ParseTiles(parts[1]);
            return parts[0] == "ankan" ? (object)new { kind = parts[0], consumed = tiles } :
                new { kind = parts[0], target = 0, tile = tiles[^1], consumed = tiles[..^1] };
        }).ToArray();
        var state = State.FromJson(JsonSerializer.Serialize(new
        {
            match_format = "hanchan", round_wind = "E", round_number = 1, self = 1, dealer, honba, sticks,
            scores = new[] { 25000, 25000, 25000, 25000 }, riichi = new[] { false, ready, false, false },
            hand, draw = tsumo ? tile : null, discards = new object[][] { [], [], [], [] },
            melds = new object[][] { [], groups, [], [] }, dora_indicators = ParseTiles(indicators)
        }));
        var action = Action.FromJson(JsonSerializer.Serialize(new { id = "w", kind = tsumo ? "tsumo" : "ron",
            target = tsumo ? 1 : 3, tile }));
        return (state, action);
    }

    [Theory]
    [InlineData(0, false, 0, 1000, 0, -1000)]
    [InlineData(1, false, 0, 1500, 0, -1500)]
    [InlineData(0, true, -700, 1500, -400, -400)]
    [InlineData(1, true, -700, 2100, -700, -700)]
    public void Payments(int dealer, bool tsumo, int a, int b, int c, int d)
    {
        var (s, w) = Case(Pinfu, "1m", tsumo, dealer);
        var score = Rules.Settle(s, w, new())!.Score;
        Assert.Equal([a, b, c, d], score.Deltas.ToArray());
        Assert.Equal((tsumo ? 2 : 1, tsumo ? 20 : 30), (score.Han, score.Fu));
        (s, w) = Case(Pinfu, "1m", tsumo, dealer, honba: 2, sticks: 3);
        var paid = Rules.Settle(s, w, new())!;
        Assert.Equal(3000, paid.Pot);
        Assert.Equal(b + 600, paid.Score.Deltas[1]);
        Assert.Equal(0, paid.Score.Deltas.Sum());
    }

    [Theory]
    [InlineData("112233m445566p88s", "1m", 4, 30, 7700)]
    [InlineData("123345m45677p789s", "3m", 1, 30, 1000)]
    [InlineData("111222333m789p55s", "9p", 2, 50, 3200)]
    [InlineData("113399m2277p44s66z", "6z", 2, 25, 1600)]
    [InlineData("111m333p444777s22z", "1m", 4, 50, 8000)]
    public void BestPlacement(string text, string tile, int han, int fu, int payment)
    {
        var (s, w) = Case(text, tile);
        var score = Rules.Settle(s, w, new())!.Score;
        Assert.Equal((han, fu, payment), (score.Han, score.Fu, score.Deltas[1]));
    }

    [Theory]
    [InlineData("19m19p19s12345677z", "7z", 2)]
    [InlineData("19m19p19s12345677z", "9s", 1)]
    [InlineData("11123456789995m", "5m", 2)]
    [InlineData("11123456789995m", "1m", 1)]
    [InlineData("11122233344455z", "1z", 3)]
    [InlineData("11122555666777z", "7z", 2)]
    [InlineData("234234666888s66z", "4s", 1)]
    [InlineData("111999m111p99911s", "9s", 1)]
    [InlineData("111m333p444777s22z", "2z", 2)]
    public void Limits(string text, string tile, int multiple)
    {
        var (s, w) = Case(text, tile, indicators: "5p");
        var score = Rules.Settle(s, w, new())!.Score;
        Assert.Equal((multiple, multiple * 32000, 0, 0), (score.Yakuman, score.Deltas[1], score.Han, score.Fu));
    }

    [Theory]
    [InlineData("234m234p67855s", "8s", "chi/234s", "断幺九 三色同顺")]
    [InlineData("123456789m123p99s", "3m", "", "一气通贯")]
    [InlineData("123789m111s99s", "1s", "chi/789p", "纯全带幺九")]
    [InlineData("123789m777z11s", "1s", "chi/789p", "中 混全带幺九")]
    [InlineData("111999m55566677z", "1m", "", "小三元 混老头 混一色 白 发")]
    [InlineData("333m333p333s55z", "3m", "pon/222z", "三色同刻 对对和")]
    [InlineData("11122233344z789m", "9m", "", "小四喜")]
    [InlineData("234m55z", "5z", "ankan/1111m daiminkan/3333p kakan/9999s", "三杠子")]
    [InlineData("55z", "5z", "ankan/1111m daiminkan/3333p kakan/9999s ankan/8888s", "四杠子")]
    public void Patterns(string text, string tile, string calls, string names)
    {
        var (s, w) = Case(text, tile, calls: calls, indicators: "6p");
        var result = Rules.Settle(s, w, new())!;
        foreach (var name in names.Split(' ')) Assert.Contains(result.Yaku, y => y.Name == name);
    }

    [Fact]
    public void RiichiRedAndLimits()
    {
        var (s, w) = Case("123406m23455p678s", "1m", ready: true, indicators: "4m4m");
        Assert.True(Rules.HasYaku(s, w, new()));
        Assert.Null(new Rules().Evaluate(s, w, []));
        Assert.Equal("ura_count", Assert.Throws<ContractException>(() => Rules.Settle(s, w, new())).Code);
        var d = Rules.Settle(s, w, new(), new Tile("4p"), new Tile("9s"))!;
        Assert.Equal((1, 2, 2, 7, 3000), (d.Red, d.Dora, d.Ura, d.Score.Han, d.Basic));
        int[] values = [1920, 3000, 4000, 4000, 6000];
        for (int n = 1; n <= values.Length; n++)
        {
            string Repeat(string a, string b) => string.Concat(Enumerable.Range(1, n).Select(i => i <= 3 ? a : b));
            (s, w) = Case(Pinfu, "1m", ready: true, indicators: Repeat("4p", "9m"));
            Assert.Equal(values[n - 1], Rules.Settle(s, w, new(), ParseTiles(Repeat("7z", "5s")).Select(t => new Tile(t)).ToArray())!.Basic);
        }
        (s, w) = Case("11122233344455m", "1m", indicators: "9m9m");
        var counted = Rules.Settle(s, w, new())!;
        Assert.Equal((0, 8000), (counted.Score.Yakuman, counted.Basic));
    }

    [Fact]
    public void Situational()
    {
        var (s, w) = Case("345m789p55522z", "2z", true, calls: "ankan/1111s", indicators: "9s2p");
        var kan = Rules.Settle(s, w, new(KanWin: true))!;
        Assert.Equal((7, 70, 4), (kan.Score.Han, kan.Score.Fu, kan.Dora));
        foreach (string kind in new[] { "daiminkan", "kakan" })
        {
            (s, w) = Case("123m789p11155z", "5z", dealer: 1, calls: kind + "/5550s");
            var exposed = Rules.Settle(s, w, new())!;
            Assert.Equal((5, 40, 1), (exposed.Score.Han, exposed.Score.Fu, exposed.Red));
        }
        (s, w) = Case(Pinfu, "1m", ready: true);
        Assert.Equal(4, Rules.Settle(s, w, new(DoubleRiichi: true, Ippatsu: true), new Tile("7z"))!.Score.Han);
        (s, w) = Case(Pinfu, "2m");
        Assert.Null(Rules.Settle(s, w, new()));
        Assert.Null(Rules.HasYaku(s, w, new(Ippatsu: true)));
        Assert.Equal(1, Rules.Settle(s, w, new(KanWin: true))!.Score.Han);
        Assert.Equal(40, Rules.Settle(s, w, new(Last: true))!.Score.Fu);
        (s, w) = Case(Pinfu, "2m", true);
        Assert.Equal(1, Rules.Settle(s, w, new(FirstDraw: true))!.Score.Yakuman);
        (s, w) = Case(Pinfu, "1m", indicators: "");
        Assert.True(Rules.HasYaku(s, w, new()));
        Assert.Equal("unknown_dora", Assert.Throws<ContractException>(() => Rules.Settle(s, w, new())).Code);
    }

    [Fact]
    public void InvalidEventsAndSnapshot()
    {
        var (s, w) = Case(Pinfu, "1m");
        foreach (var (key, value, error) in new (string, object?, string)[] {
            ("hand", new string?[13], "unknown_hand"), ("dealer", null, "unknown_wind"),
            ("round_wind", null, "unknown_wind"), ("riichi", null, "unknown_events"),
            ("sticks", null, "unknown_payment") })
        {
            var data = System.Text.Json.Nodes.JsonNode.Parse(s.ToJson())!;
            data[key] = JsonSerializer.SerializeToNode(value);
            var invalid = State.FromJson(data.ToJsonString());
            Assert.Equal(error, Assert.Throws<ContractException>(() => Rules.Settle(invalid, w, new())).Code);
            Assert.Equal(key == "sticks" ? true : (bool?)null, Rules.HasYaku(invalid, w, new()));
        }
        Assert.Null(Rules.HasYaku(s, w, new(FirstDraw: true)));
        Assert.Null(Rules.HasYaku(s, w, new(KanWin: true, Last: true)));
        Assert.Null(Rules.HasYaku(s, w, new(Riichi: true)));
        (s, _) = Case("5555m123456p789s1z", "1z");
        var fifth = Action.FromJson(JsonSerializer.Serialize(new { id = "r", kind = "ron", target = 3, tile = "0m" }));
        Assert.Null(Rules.HasYaku(s, fifth, new()));
        Assert.Equal("tile_count", Assert.Throws<ContractException>(() => Rules.Settle(s, fifth, new())).Code);
    }

    [Fact]
    public void Permutations()
    {
        var rng = new Random(19);
        var hand = ParseTiles("112233m445566p88s");
        for (int i = 0; i < 25; i++)
        {
            rng.Shuffle(hand);
            var (s, w) = Case(string.Concat(hand), "1m");
            var best = Rules.Settle(s, w, new())!;
            Assert.Equal((4, 30, 7700), (best.Score.Han, best.Score.Fu, best.Score.Deltas[1]));
        }
    }

    [Fact]
    public void ShapeAgainstShanten()
    {
        var rng = new Random(1901);
        var math = new TileMath();
        foreach (var text in new[] { Pinfu, "111222333m789p55s", "19m19p19s12345677z", "113399m2277p44s66z" })
        {
            var hand = ParseTiles(text);
            for (int i = 0; i < 24; i++)
            {
                rng.Shuffle(hand);
                var tile = hand[rng.Next(hand.Length)];
                var (s, w) = Case(string.Concat(hand[..^1]) + tile, tile, true, indicators: "");
                Assert.Equal(math.Calculate(s).Minimum == -1, Rules.HasYaku(s, w, new()));
            }
        }
    }
}
