using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;
using Xunit;

namespace MahjongCodex.GameState.Tests;

public sealed class StateTests
{
    private readonly Tracker tracker = new(new(TableSourceKind.AkagiLog, 7), "test", "east_only");
    private const string Tiles = "1m 2m 4m 5mr 8m 3p 4p 6p 9p 6s 7s P P";
    private int seq;

    private TableSnapshot Feed(object e, bool live = true, long epoch = 1) =>
        tracker.Feed(new(RowKind.MjaiEvent, epoch, ++seq, TimeSpan.FromSeconds(10), live,
            JsonSerializer.SerializeToElement(new { kind = "mjai_event", @event = e })));

    private TableSnapshot Open(int self = 0, int dealer = 0, string tiles = Tiles)
    {
        if (seq == 0) Feed(new { type = "start_game", id = self });
        var hands = Enumerable.Range(0, 4).Select(i => i == self ? tiles.Split(' ') : Enumerable.Repeat("?", 13).ToArray());
        return Feed(new { type = "start_kyoku", oya = dealer, bakaze = "E", kyoku = 1, honba = 0,
            kyotaku = 0, scores = new[] { 25000, 25000, 25000, 25000 }, dora_marker = "2p", tehais = hands });
    }

    private TableSnapshot Draw(int actor, string pai = "?", bool live = true) =>
        Feed(new { type = "tsumo", actor, pai }, live);
    private TableSnapshot Drop(int actor, string pai, bool tsumogiri = true) =>
        Feed(new { type = "dahai", actor, pai, tsumogiri });

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RotationHistoryAndNewHand(int seat)
    {
        var initial = Open(seat, seat);
        var history = Draw(seat, "5pr", false);
        Assert.Null(history.Key);
        Assert.Equal("0p", history.State!.Draw!.Code);
        Drop(seat, "5pr");
        for (int i = 1; i <= 3; i++)
        {
            int other = (seat + i) % 4;
            var hidden = Draw(other, "7m");
            Assert.Null(hidden.Prefix[^1].Draw);
            Drop(other, $"{i}s");
        }
        seq++; // a reaction consumed by Guard and Matcher only
        var turn = Draw(seat, "5pr");
        Assert.Equal("test/1/10", turn.Key!.DecisionId);
        Assert.Equal(65, turn.State!.Remaining);
        Assert.Equal(9, turn.Prefix.Length);
        Assert.Equal(13, initial.State!.Hand.Length);
        Assert.Equal(14, history.State.Hand.Length);
        Assert.Empty(history.State.Discards[seat]);
        Assert.True(tracker.Context?.Scoring is { FirstDraw: false });
        Feed(new { type = "hora", actor = seat, target = seat, pai = "5pr" });
        Assert.Null(tracker.Memory);
        Feed(new { type = "end_kyoku" });
        var reset = Open(seat, seat);
        Assert.Empty(reset.Prefix);
        Assert.Equal(70, reset.State!.Remaining);
        Assert.Equal("opening", Assert.Single(tracker.Memory!.Changed));
        Assert.Equal("test/2/14", Draw(seat, "5pr").Key!.DecisionId);
        Feed(new { type = "ryukyoku" });
        Feed(new { type = "end_kyoku" });
        Assert.Null(Feed(new { type = "end_game" }).State);
        Assert.Null(tracker.Prefix);
    }

    [Theory]
    [InlineData("gap")]
    [InlineData("epoch")]
    [InlineData("duplicate")]
    [InlineData("hidden")]
    [InlineData("missing_draw")]
    [InlineData("unsupported")]
    [InlineData("wrong_tile")]
    [InlineData("missing_acceptance")]
    public void InvalidStreamStaysDisabled(string fault)
    {
        Open();
        TableSnapshot Bad()
        {
            switch (fault)
            {
                case "gap": return Feed(new { type = "tsumo", actor = 0, pai = "3s", seq = 3 });
                case "epoch": return Feed(new { type = "tsumo", actor = 0, pai = "3s" }, epoch: 2);
                case "duplicate": seq--; return Draw(0, "3s");
                case "hidden": return Draw(0);
                case "missing_draw": return Drop(0, "1m");
                case "wrong_tile": Draw(0, "3s"); return Drop(0, "1m");
                case "missing_acceptance":
                    Draw(0, "3s"); Drop(0, "3s"); Draw(1);
                    Feed(new { type = "reach", actor = 1 });
                    Drop(1, "6s");
                    return Draw(2);
                default: return Feed(new { type = "unknown" });
            }
        }
        Assert.Equal("web_state_invalid", Assert.Throws<ContractException>(() => Bad()).Code);
        Assert.Null(tracker.Prefix);
        Assert.Null(tracker.Memory);
        Assert.Null(tracker.Context?.Window);
        Assert.Equal("desynchronized", Assert.Throws<ContractException>(() => Draw(0, "3s")).Code);
    }

    [Fact]
    public void MarkerPositionsAndFrozenOpening()
    {
        Open(1);
        Draw(0);
        Feed(new { type = "ankan", actor = 0, consumed = new[] { "C", "C", "C", "C" } });
        Feed(new { type = "dora", dora_marker = "5sr" });
        Draw(0);
        Feed(new { type = "reach", actor = 0 });
        var declared = Drop(0, "5m");
        Assert.Equal("riichi", declared.Prefix[^1].Kind);
        Assert.False(declared.State!.Riichi!.Value[0]);
        Feed(new { type = "reach_accepted", actor = 0 });
        var turn = Draw(1, "5pr");
        Assert.NotNull(turn.Key);
        Assert.Equal(24000, turn.State!.Scores[0]);
        Assert.Equal(1, turn.State.Sticks);
        Assert.Equal(0, Assert.Single(tracker.Memory!.Strategy.Threats));
        Assert.Contains("0m", tracker.Memory.Strategy.Genbutsu[0].Tiles);
        var p = tracker.Prefix!;
        Assert.Equal(25000, p.Opening.Scores[0]);
        Assert.Equal(13, p.Opening.Hand.Length);
        Assert.Single(p.Opening.DoraIndicators);
        Assert.Equal(new Marker[] { new(2, "dora", null, new("0s")), new(3, "reach", 0, null),
            new(4, "reach_accepted", 0, null) }, p.Markers);
    }

    [Fact]
    public void SelfChiConsumesExactlyTwo()
    {
        Open(1);
        Draw(0);
        Drop(0, "3m");
        var call = Feed(new { type = "chi", actor = 1, target = 0, pai = "3m", consumed = new[] { "1m", "2m" } });
        Assert.Equal(11, call.State!.Hand.Length);
        Assert.Equal(1, call.State.Discards[0][0].CalledBy);
        Assert.NotNull(call.Key);
        Assert.Equal(10, Drop(1, "8m", false).State!.Hand.Length);
    }

    [Fact]
    public void AddedKanKeepsOriginalProvider()
    {
        Open(1);
        Draw(0); Drop(0, "P");
        Feed(new { type = "pon", actor = 1, target = 0, pai = "P", consumed = new[] { "P", "P" } });
        Drop(1, "8m", false);
        foreach (int a in new[] { 2, 3, 0 }) { Draw(a); Drop(a, "9s"); }
        Draw(1, "P");
        var kan = Feed(new { type = "kakan", actor = 1, pai = "P", consumed = new[] { "P", "P", "P" } });
        Assert.Null(kan.Prefix[^1].Move!.Target);
        Assert.Equal(0, Assert.Single(kan.State!.Melds[1]).Target);
        Assert.Equal(10, kan.State.Hand.Length);
        Assert.Null(Draw(1, "5pr").Key);
        Drop(1, "5pr");
        Assert.Throws<ContractException>(() => Draw(2));
    }

    [Fact]
    public void OpenKanWithReplacement()
    {
        Open(1, 0, Tiles.Replace("8m", "P"));
        Draw(0); Drop(0, "P");
        Feed(new { type = "daiminkan", actor = 1, target = 0, pai = "P", consumed = new[] { "P", "P", "P" } });
        Feed(new { type = "dora", dora_marker = "E" });
        var replacement = Draw(1, "5pr");
        Assert.Equal(14, replacement.State!.EffectiveCount);
        Assert.True(tracker.Context!.Scoring.KanWin);
    }

    [Fact]
    public void TenpaiEstimateAndSpecialButtons()
    {
        Open(tiles: "1m 2m 3m 4m 5m 6m 1p 2p 3p 7s 8s P P");
        Assert.Equal(0, tracker.Memory!.Strategy.Shanten);
        Assert.NotNull(tracker.Memory.Strategy.TsumoEstimate);
        Assert.Null(Draw(0, "6s").Key);
    }

    [Fact]
    public void ManualKeepsUnknownsAndRedFive()
    {
        Dictionary<string, string> input = new()
        {
            ["--hand"] = "12408m3469p67s55z", ["--draw"] = "0p", ["--round"] = "S2,1,0,3",
            ["--format"] = "半庄战", ["--rivers"] = "-/6m@2/-/-", ["--melds"] = "2:pon:1:6m:66m"
        };
        var state = Snapshots.Manual(input, "web");
        Assert.Equal("0p", state.Draw!.Code);
        Assert.Equal(14, state.Hand.Length);
        Assert.Equal(2, state.Discards[1][0].CalledBy);
        Assert.False(state.HistoryComplete);
        Assert.Null(state.Scores[0]);
        var vision = Snapshots.Observe(new(TableSourceKind.SteamVision, 1), 1, true, state,
            "m/1/2", new("draw", null, null, []), TimeSpan.FromSeconds(5), new Rules());
        Assert.Equal(SyncStatus.Desynchronized, vision.Sync);
        Assert.Null(vision.Key);
        input["--riichi"] = "0,1,0";
        Assert.Throws<ContractException>(() => Snapshots.Manual(input, "web"));
        input.Remove("--riichi");
        input["--draw"] = "8z";
        Assert.Throws<ContractException>(() => Snapshots.Manual(input, "web"));
    }
    [Fact]
    public void WholeWallAndContextExpiry()
    {
        Open(1);
        var wall = (from suit in "mps" from rank in Enumerable.Range(1, 9)
                    from copy in Enumerable.Range(0, 4)
                    select $"{rank}{suit}" + (rank == 5 && copy == 0 ? "r" : "")).ToList();
        foreach (var t in (Tiles + " 2p").Split(' ')) wall.Remove(t);
        for (int i = 0; i < 70; i++)
        {
            int actor = i % 4;
            var turn = Draw(actor, actor == 1 ? wall[i] : "?");
            Assert.Equal(69 - i, turn.State!.Remaining);
            var context = tracker.Context;
            if (actor == 1)
            {
                Assert.NotNull(context);
                Assert.Equal(turn.Key, context.Key);
                Assert.Equal(i == 69, context.Scoring.Last);
                Assert.Equal(turn.Prefix, context.Prefix.Events);
            }
            else Assert.Null(context);
            Drop(actor, wall[i]);
            Assert.Null(tracker.Context);
            if (context != null) Assert.Equal(2 * i + 1, context.Prefix.Events.Length);
        }
        Feed(new { type = "ryukyoku" });
        Feed(new { type = "end_kyoku" });
        Assert.True(tracker.Prefix!.Ended);
    }

    [Fact]
    public void DeclaredMemoryAndAcceptedScoreAreSeparate()
    {
        Open(tiles: "1m 2m 3m 4m 5m 6m 1p 2p 3p 7s 8s P P");
        Assert.Null(Draw(0, "C").Key);
        Feed(new { type = "reach", actor = 0 });
        var discard = Drop(0, "C");
        Assert.Equal("locked", tracker.Memory!.Strategy.Stance);
        Assert.Null(tracker.Memory.Strategy.TsumoEstimate);
        Assert.Equal(25000, discard.State!.Scores[0]);
        Assert.Equal(24000, Feed(new { type = "reach_accepted", actor = 0 }).State!.Scores[0]);
        for (int i = 1; i <= 3; i++) { Draw(i); Drop(i, "9s"); }
        Assert.Null(Draw(0, "F").Key);
        Assert.Throws<ContractException>(() => Drop(0, "P", false));
    }

    [Fact]
    public void MultiRonPreservesDiscardTarget()
    {
        Open();
        Draw(0, "5pr");
        Drop(0, "5pr");
        Feed(new { type = "hora", actor = 1, target = 0 });
        var second = Feed(new { type = "hora", actor = 2, target = 0, pai = "5pr" });
        Assert.Equal("ron", second.Prefix[^1].Kind);
        Assert.Throws<ContractException>(() => Feed(new { type = "hora", actor = 2, target = 0 }));
    }

    [Fact]
    public void UnknownOpeningAndFormatCannotStart()
    {
        Assert.Throws<ContractException>(() => new Tracker(new(TableSourceKind.AkagiLog, 1), "m", "unknown"));
        Assert.Throws<ContractException>(() => Open(tiles: Tiles.Replace("8m", "?")));
        Assert.Null(tracker.Context);
    }

    [Fact]
    public void WrongCalledTileCannotMutatePreviousSnapshot()
    {
        Open(1);
        Draw(0);
        var prior = Drop(0, "C");
        Assert.Throws<ContractException>(() => Feed(new { type = "pon", actor = 1, target = 0,
            pai = "P", consumed = new[] { "P", "P" } }));
        Assert.Null(prior.State!.Discards[0][0].CalledBy);
        Assert.Null(tracker.Context);
    }

    [Fact]
    public void DelayedIndicatorDoesNotOpenWindow()
    {
        Open(tiles: Tiles.Replace("8m", "P"));
        Draw(0, "P");
        Feed(new { type = "ankan", actor = 0, consumed = new[] { "P", "P", "P", "P" } });
        Assert.Null(Draw(0, "N").Key);
        Assert.Null(Feed(new { type = "dora", dora_marker = "E" }).Key);
        Assert.Null(tracker.Context);
        Drop(0, "N");
        Assert.Equal(67, Draw(1).State!.Remaining);
    }
}
