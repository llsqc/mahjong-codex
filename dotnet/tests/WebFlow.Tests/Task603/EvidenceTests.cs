using MahjongCodex.WebFlow.Tests.Task602;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task603;

public sealed class EvidenceTests
{
    private readonly PracticeFixture f = new() { Self = 2 };
    private void At(int ms) => f.Now = TimeSpan.FromMilliseconds(ms);
    private PracticeFlow Open()
    {
        var flow = new PracticeFlow("east_only", f);
        flow.Feed(f.Start());
        flow.Feed(f.Hand());
        At(100);
        flow.Feed(f.Draw());
        flow.MarkDisplayed();
        return flow;
    }

    [Theory]
    [InlineData(0, 0, 0, false)]
    [InlineData(200, 301, 4999, false)]
    [InlineData(4999, 4999, 5000, true)]
    [InlineData(2, 5000, 7200001, true)]
    public void FirstDisplayAndExpiry(int match, int display, int cut, bool expired)
    {
        var flow = Open();
        At(100 + match);
        flow.Feed(f.Reply());
        At(100 + display);
        flow.MarkDisplayed();
        At(100 + cut);
        flow.MarkDisplayed();
        flow.Feed(f.Cut());
        flow.MarkDisplayed();
        Assert.Equal(expired ? null : "0m", Assert.Single(flow.Plays).Suggested);
        Assert.Equal(new PracticeEvidence("normal", "0m", false, match, expired,
            display < 5000 ? display : null, Math.Min(cut, 7200000)), Assert.Single(flow.Evidence));
    }

    [Theory]
    [InlineData(5000, "5mr")]
    [InlineData(20, "9m")]
    public void NeverBindLateOrIllegal(int reply, string tile)
    {
        var flow = Open();
        At(100 + reply);
        flow.Feed(f.Reply(tile));
        flow.MarkDisplayed();
        At(6100);
        flow.Feed(f.Cut());
        Assert.Equal(new PracticeEvidence("normal", null, null, null, false, null, 6000) { MissReason = "no_match" },
            Assert.Single(flow.Evidence));
    }

    [Fact]
    public void NoDisplayAndReset()
    {
        var flow = Open();
        flow.Feed(f.Reply());
        flow.Feed(f.Cut());
        var old = flow.Evidence;
        Assert.Equal(new PracticeEvidence("normal", "0m", false, 0, false, null, 0), Assert.Single(old));
        f.Seq++;
        flow.Feed(f.End());
        Assert.Empty(old);
        Assert.Empty(flow.Evidence);
        Assert.Empty(flow.Plays);
        foreach (var row in f.Game()) flow.Feed(row);
        Assert.True(flow.Completed);
        var saved = flow.Evidence;
        flow.Feed(f.Start());
        Assert.Single(saved);
        Assert.Empty(flow.Evidence);
    }

    [Fact]
    public void ReachKeepsEvidenceAndAcceptanceLocksOnlyThisHand()
    {
        var flow = new PracticeFlow("hanchan", f);
        flow.Feed(f.Start());
        string[] tiles = ["1m","2m","3m","4m","5m","6m","7p","8p","9p","2s","3s","4s","P"];
        flow.Feed(f.Event(new { type = "start_kyoku", oya = f.Self, bakaze = "E", kyoku = 1,
            honba = 0, kyotaku = 0, scores = new[] {25000,25000,25000,25000}, dora_marker = "9p",
            tehais = Enumerable.Range(0,4).Select(i => i == f.Self ? tiles : Enumerable.Repeat("?",13).ToArray()) }));
        flow.Feed(f.Draw());
        At(65);
        flow.Feed(f.Reply("1m", true));
        // Tracker refuses a decision window when the riichi button is not verified.
        Assert.Null(flow.Suggestion);
        flow.MarkDisplayed();
        At(80);
        flow.Feed(f.Event(new { type = "reach", actor = f.Self }));
        Assert.Null(flow.Suggestion);
        At(250);
        flow.Feed(f.Cut());
        Assert.Null(Assert.Single(flow.Plays).Suggested);
        Assert.Equal(new PracticeEvidence("riichi", null, null, null, false, null, 250) { MissReason = "no_window" }, Assert.Single(flow.Evidence));
        flow.Feed(f.Event(new { type = "reach_accepted", actor = f.Self }));
        foreach (var actor in new[]{3,0,1})
        {
            flow.Feed(f.Event(new { type = "tsumo", actor, pai = "?" }));
            flow.Feed(f.Event(new { type = "dahai", actor, pai = "8s", tsumogiri = true }));
        }
        At(300);
        flow.Feed(f.Draw());
        At(440);
        flow.Feed(f.Cut());
        Assert.Equal(new PracticeEvidence("locked", null, null, null, false, null, 140) { MissReason = "no_window" }, flow.Evidence[1]);
        foreach (var row in f.FinishHand()) flow.Feed(row);
        flow.Feed(f.Hand(2));
        flow.Feed(f.Draw());
        flow.Feed(f.Cut());
        Assert.Equal("normal", flow.Evidence[2].Kind);
        Assert.Equal(flow.Plays.Count, flow.Evidence.Count);
    }

    [Theory]
    [InlineData("pon", "P", "P", "P")]
    [InlineData("chi", "3m", "1m", "2m")]
    public void CallStartsOwnTimer(string call, string tile, string a, string b)
    {
        var flow = Open();
        flow.Feed(f.Reply());
        flow.MarkDisplayed();
        flow.Feed(f.Cut());
        foreach (var actor in new[]{3,0,1})
        {
            flow.Feed(f.Event(new { type = "tsumo", actor, pai = "?" }));
            flow.Feed(f.Event(new { type = "dahai", actor, pai = actor == 1 ? tile : "9s", tsumogiri = true }));
        }
        At(500);
        flow.Feed(f.Event(new { type = call, actor = f.Self, target = 1, pai = tile, consumed = new[]{a,b} }));
        At(825);
        flow.Feed(f.Event(new { type = "dahai", actor = f.Self, pai = "8m", tsumogiri = false }));
        Assert.Equal(new PracticeEvidence("normal", null, null, null, false, null, 325) { MissReason = "no_match" }, flow.Evidence[1]);
    }

    [Fact]
    public void DelayedProcessingUsesTriggerSeenAndFirstDisplay()
    {
        var flow = new PracticeFlow("east_only", f);
        flow.Feed(f.Start());
        flow.Feed(f.Hand());
        At(700);
        var draw = f.Draw();
        At(950);
        flow.Feed(draw);
        var reply = f.Reply();
        At(1010);
        flow.Feed(reply);
        At(1070);
        flow.MarkDisplayed();
        At(1110);
        flow.MarkDisplayed();
        At(1200);
        flow.Feed(f.Cut());
        Assert.Equal(new PracticeEvidence("normal", "0m", false, 310, false, 370, 500), Assert.Single(flow.Evidence));
    }

    [Fact]
    public void UnfinishedMatchCannotCrossGapOrHandBoundary()
    {
        var flow = Open();
        flow.Feed(f.Reply());
        flow.MarkDisplayed();
        f.Seq++;
        flow.Feed(f.Cut());
        Assert.False(flow.Active);
        Assert.Empty(flow.Evidence);
        flow.Feed(f.Start());
        flow.Feed(f.Hand());
        flow.Feed(f.Draw());
        flow.Feed(f.Reply());
        flow.MarkDisplayed();
        foreach (var row in f.FinishHand()) flow.Feed(row);
        flow.Feed(f.Hand(2));
        At(300);
        flow.Feed(f.Draw());
        At(400);
        flow.Feed(f.Cut());
        Assert.Equal(new PracticeEvidence("normal", null, null, null, false, null, 100) { MissReason = "no_match" }, Assert.Single(flow.Evidence));
    }
}
