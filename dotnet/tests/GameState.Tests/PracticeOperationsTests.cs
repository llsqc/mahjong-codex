using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;
using Xunit;

namespace MahjongCodex.GameState.Tests;

public sealed class PracticeOperationsTests
{
    private const string Ready = "1m 2m 3m 1p 2p 3p 1s 2s 3s 4m 5m P P";
    private const string Calls = "2m 3m 4m 5mr 5m 6m 7m 2p 4p 6p 8p 2s 9s";
    private Tracker tracker = null!;
    private long seq;

    private TableSnapshot Feed(object e, bool live = true) =>
        tracker.Feed(new(RowKind.MjaiEvent, 1, ++seq, TimeSpan.FromSeconds(seq), live,
            JsonSerializer.SerializeToElement(new { kind = "mjai_event", @event = e })));

    private void Start(int dealer, string tiles = Ready, string format = "east_only", bool practice = true)
    {
        tracker = new(new(TableSourceKind.AkagiLog, 42), "test", format) { PracticeOperations = practice };
        seq = 0;
        Feed(new { type = "start_game", id = 0 });
        Feed(new { type = "start_kyoku", oya = dealer, bakaze = "E", kyoku = 1, honba = 0,
            kyotaku = 0, scores = new[] { 25000, 25000, 25000, 25000 }, dora_marker = "8s",
            tehais = new[] { tiles.Split(' '), [], [], [] } });
    }

    private TableSnapshot Draw(int actor, string pai = "?") => Feed(new { type = "tsumo", actor, pai });
    private TableSnapshot Drop(int actor, string pai, bool tsumogiri = true, bool live = true) =>
        Feed(new { type = "dahai", actor, pai, tsumogiri }, live);

    private TableSnapshot Other(int actor, string pai)
    {
        Draw(actor);
        return Drop(actor, pai);
    }

    private LegalActions Window(TableSnapshot snapshot, string phase)
    {
        Assert.NotNull(snapshot.Key);
        Assert.Equal(snapshot.Key, tracker.Context!.Key);
        Assert.Equal(phase, tracker.Context.Window.Phase);
        Assert.Empty(tracker.Context.Window.Buttons);
        Assert.Equal(TimeSpan.FromSeconds(seq + 5), snapshot.Deadline);
        Assert.True(snapshot.Legal!.Complete);
        return snapshot.Legal;
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public void RedChiVariantsAndKuikae(string format)
    {
        Start(3, Calls, format);
        var reaction = Window(Other(3, "4m"), "discard");
        Assert.Equal(5, reaction.Actions.Count(a => a.Kind == "chi"));
        Assert.Single(reaction.Actions, a => a.Kind == "pass");
        var after = Window(Feed(new { type = "chi", actor = 0, target = 3, pai = "4m",
            consumed = new[] { "6m", "5mr" } }), "after_call");
        Assert.All(after.Actions, a =>
        {
            Assert.Equal("discard", a.Kind);
            Assert.False(a.Move.Tsumogiri);
            Assert.DoesNotContain(a.Move.Tile!.Code, new[] { "4m", "7m" });
        });
        Assert.Equal(10, Drop(0, "5m", false).State!.Hand.Length);
        Assert.Null(tracker.Context);
    }

    [Fact]
    public void IllegalKuikaeCannotAdvance()
    {
        Start(3, Calls);
        Other(3, "4m");
        Feed(new { type = "chi", actor = 0, target = 3, pai = "4m", consumed = new[] { "6m", "5mr" } });
        Assert.Throws<ContractException>(() => Drop(0, "7m", false));
        Assert.Null(tracker.Context);
        Assert.Null(tracker.Prefix);
    }

    [Fact]
    public void PonOrOpenKanAndReplacement()
    {
        Start(2, "P P P 1m 2m 3m 1p 2p 3p 1s 2s 3s C");
        var actions = Window(Other(2, "P"), "discard").Actions;
        Assert.Equal(["pon", "daiminkan", "pass"], actions.Select(a => a.Kind));
        Feed(new { type = "daiminkan", actor = 0, target = 2, pai = "P", consumed = new[] { "P", "P", "P" } });
        Feed(new { type = "dora", dora_marker = "S" });
        Assert.Contains(Window(Draw(0, "C"), "draw").Actions, a => a.Kind == "tsumo");
        Assert.True(tracker.Context!.Scoring.KanWin);
        Assert.Null(Feed(new { type = "hora", actor = 0, target = 0 }).Key);
    }

    [Fact]
    public void PonRedAndUpgrade()
    {
        Start(2, "5p 5p 2m 4m 6m 7m 9m 1s 2s 4s 6s 8s 9s");
        Other(2, "5p");
        Window(Feed(new { type = "pon", actor = 0, target = 2, pai = "5p", consumed = new[] { "5p", "5p" } }), "after_call");
        Drop(0, "9s", false);
        Other(1, "P"); Other(2, "C"); Other(3, "F");
        var kakan = Assert.Single(Window(Draw(0, "5pr"), "draw").Actions, a => a.Kind == "kakan");
        Assert.Equal("0p", kakan.Move.Tile!.Code);
        Feed(new { type = "kakan", actor = 0, pai = "5pr", consumed = new[] { "5p", "5p", "5p" } });
        Feed(new { type = "dora", dora_marker = "N" });
        Window(Draw(0, "2p"), "draw");
        Assert.Equal(10, Drop(0, "2p").State!.Hand.Length);
    }

    [Fact]
    public void ReadyDrawCanWinOrDeclareButLegacyCannotGuessButtons()
    {
        Start(0, practice: false);
        Assert.Null(Draw(0, "6m").Key);
        Start(0);
        var actions = Window(Draw(0, "6m"), "draw").Actions;
        Assert.True(tracker.Context!.Scoring.FirstDraw);
        Assert.Contains(actions, a => a.Kind == "tsumo");
        Assert.Contains(actions, a => a.Kind == "riichi");
        Assert.DoesNotContain(actions, a => a.Kind == "pass");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MissedRonEvenInHistoryLastsUntilOwnDraw(bool live)
    {
        Start(1);
        Draw(1);
        var first = Drop(1, "6m", live: live);
        if (live) Assert.Equal(["ron", "pass"], Window(first, "discard").Actions.Select(a => a.Kind));
        else Assert.Null(first.Key);
        Assert.Null(Other(2, "3m").Key);
        Other(3, "N");
        Window(Draw(0, "C"), "draw");
        Assert.Equal(PassedWin.Clear, tracker.Context!.Passed);
        Drop(0, "C");
        Assert.Contains(Window(Other(1, "6m"), "discard").Actions, a => a.Kind == "ron");
        Feed(new { type = "hora", actor = 0, target = 1, pai = "6m" });
        Assert.Null(tracker.Context);
    }

    [Fact]
    public void DiscardFuritenAndPurePassHaveNoWindow()
    {
        Start(0);
        Draw(0, "6m"); Drop(0, "6m");
        Assert.Null(Other(1, "3m").Key);
        Assert.Null(Other(2, "C").Key);
        Assert.Null(tracker.Context);
    }

    private void Declare()
    {
        Assert.Contains(Window(Draw(0, "C"), "draw").Actions, a => a.Kind == "riichi");
        Feed(new { type = "reach", actor = 0 });
        Drop(0, "C");
        Feed(new { type = "reach_accepted", actor = 0 });
    }

    [Fact]
    public void LockedPassPersistsAndForcedDiscardIsVisible()
    {
        Start(0);
        Declare();
        Assert.Contains(Window(Other(1, "6m"), "discard").Actions, a => a.Kind == "ron");
        Assert.Null(Other(2, "3m").Key);
        Assert.Null(Other(3, "P").Key);
        var forced = Assert.Single(Window(Draw(0, "N"), "draw").Actions);
        Assert.Equal(PassedWin.Riichi, tracker.Context!.Passed);
        Assert.True(forced.Move.Tsumogiri);
        Drop(0, "N");
        Assert.Null(Other(1, "6m").Key);
        Other(2, "S"); Other(3, "W");
        Assert.Contains(Window(Draw(0, "3m"), "draw").Actions, a => a.Kind == "tsumo");
    }

    [Fact]
    public void LockedConcealedKanMustKeepWaits()
    {
        Start(0, "5p 5p 5p 1m 2m 3m 1s 2s 3s C C 4m 5m");
        Declare();
        Other(1, "N"); Other(2, "W"); Other(3, "S");
        var actions = Window(Draw(0, "5pr"), "draw").Actions;
        Assert.Equal(["discard", "ankan"], actions.Select(a => a.Kind));
        Feed(new { type = "ankan", actor = 0, consumed = new[] { "5p", "5pr", "5p", "5p" } });
        Feed(new { type = "dora", dora_marker = "E" });
        Assert.Contains(Window(Draw(0, "6m"), "draw").Actions, a => a.Kind == "tsumo");
    }

    [Fact]
    public void RobAddedKanBeforeIndicator()
    {
        Start(1);
        Other(1, "6m");
        Feed(new { type = "pon", actor = 2, target = 1, pai = "6m", consumed = new[] { "6m", "6m" } });
        Drop(2, "7s", false);
        Other(3, "9p");
        Draw(0, "C"); Drop(0, "C");
        Other(1, "7s"); Draw(2);
        var kan = Feed(new { type = "kakan", actor = 2, pai = "6m", consumed = new[] { "6m", "6m", "6m" } });
        Assert.Equal(["ron", "pass"], Window(kan, "kakan").Actions.Select(a => a.Kind));
        Assert.True(tracker.Context!.Scoring.KanWin);
        Feed(new { type = "hora", actor = 0, target = 2 });
    }

    [Fact]
    public void OnlyKokushiCanRobConcealedKan()
    {
        TableSnapshot Kan()
        {
            Draw(1);
            return Feed(new { type = "ankan", actor = 1, consumed = new[] { "9m", "9m", "9m", "9m" } });
        }
        Start(1, "1m 1m 1p 9p 1s 9s E S W N P F C");
        Assert.Equal(["ron", "pass"], Window(Kan(), "ankan").Actions.Select(a => a.Kind));
        Start(1, "1m 2m 3m 1p 2p 3p 1s 2s 3s 7m 8m P P");
        Assert.Null(Kan().Key);
    }

    [Fact]
    public void NineTerminalsCannotPublishPartialActions()
    {
        Start(0, "1m 1m 1p 9p 1s 9s E S W N P F C");
        Assert.Null(Draw(0, "9m").Key);
        Assert.Null(tracker.Context);
        Feed(new { type = "ryukyoku" });
        Feed(new { type = "end_kyoku" });
        Assert.Null(Feed(new { type = "end_game" }).Key);
    }

    [Fact]
    public void DeclaredDiscardCanBeCalledAfterAcceptance()
    {
        Start(3, Calls);
        Draw(3);
        Feed(new { type = "reach", actor = 3 });
        Assert.Contains(Window(Drop(3, "4m"), "discard").Actions, a => a.Kind == "chi");
        Assert.Null(Feed(new { type = "reach_accepted", actor = 3 }).Key);
        Assert.Null(tracker.Context);
        Window(Feed(new { type = "chi", actor = 0, target = 3, pai = "4m",
            consumed = new[] { "2m", "3m" } }), "after_call");
    }

    [Fact]
    public void NoYakuDoesNotCreateRon()
    {
        Start(1, "1m 3m 4m 5mr 6m 2p 3p 4p 5p 5p 6s 7s 8s");
        Assert.Null(Other(1, "2m").Key);
        Assert.Null(tracker.Context);
    }

    [Fact]
    public void MultipleWinnersCanUseTheSameTrigger()
    {
        Start(1);
        Window(Other(1, "6m"), "discard");
        Feed(new { type = "hora", actor = 2, target = 1, pai = "6m" });
        Assert.Null(Feed(new { type = "hora", actor = 0, target = 1 }).Key);
        Feed(new { type = "end_kyoku" });
        Assert.True(tracker.Prefix!.Ended);
    }

    [Fact]
    public void LockedKanThatChangesWaitIsRejected()
    {
        Start(0, "1m 1m 1m 2m 3m 4p 5p 6p 1s 2s 3s C C");
        Declare();
        Other(1, "N"); Other(2, "W"); Other(3, "S");
        var actions = Window(Draw(0, "1m"), "draw").Actions;
        Assert.DoesNotContain(actions, a => a.Kind == "ankan");
        Assert.Throws<ContractException>(() => Feed(new { type = "ankan", actor = 0,
            consumed = new[] { "1m", "1m", "1m", "1m" } }));
        Assert.Null(tracker.Context);
    }

    [Fact]
    public void DelayedIndicatorCannotPublishAnIncompleteWindow()
    {
        Start(0, "P P P 1m 2m 3m 1p 2p 3p 1s 2s 3s C");
        Draw(0, "P");
        Feed(new { type = "ankan", actor = 0, consumed = new[] { "P", "P", "P", "P" } });
        Assert.Null(Draw(0, "C").Key);
        Assert.Null(tracker.Context);
        Assert.Null(Feed(new { type = "dora", dora_marker = "S" }).Key);
        Drop(0, "C");
        Other(1, "E");
    }
}
