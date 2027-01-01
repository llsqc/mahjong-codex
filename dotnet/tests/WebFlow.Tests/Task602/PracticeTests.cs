using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task602;

public sealed class PracticeTests
{
    private readonly PracticeFixture f = new() { Self = 2 };
    private PracticeFlow Open(string format = "east_only")
    {
        var flow = new PracticeFlow(format, f);
        flow.Feed(f.Start());
        flow.Feed(f.Hand());
        flow.Feed(f.Draw());
        Assert.True(flow.Active);
        Assert.Equal(format,flow.Snapshot!.State!.MatchFormat);
        Assert.NotNull(flow.Snapshot.Key);
        Assert.Empty(flow.Snapshot.Legal!.Reasons);
        return flow;
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public void TwoHands(string format)
    {
        var flow = Open(format);
        flow.Feed(f.Reply());
        Assert.Equal("0m",flow.Suggestion!.Move.Tile!.Code);
        var cut = f.Cut();
        flow.Feed(cut);
        flow.Feed(cut);
        Assert.Null(flow.Suggestion);
        Assert.Equal(new PracticePlay(1,5,"1m",true,"0m",false),Assert.Single(flow.Plays));
        foreach(var row in f.FinishHand()) flow.Feed(row);
        flow.Feed(f.Hand(2));
        flow.Feed(f.Draw());
        flow.Feed(f.Cut());
        foreach(var row in f.FinishHand()) flow.Feed(row);
        flow.Feed(f.End());
        Assert.True(flow.Completed);
        Assert.False(flow.Active);
        Assert.Equal(2,flow.Hands);
        Assert.Equal(new PracticePlay(2,10,"1m",true,null,null),flow.Plays[1]);
        var saved=flow.Plays;
        flow.Feed(f.Start());
        Assert.True(flow.Active);
        Assert.False(flow.Completed);
        Assert.Empty(flow.Plays);
        Assert.Equal(2,saved.Count);
    }

    [Fact]
    public void HistoricalStartAndReplayedBoundary()
    {
        var flow = new PracticeFlow("east_only",f);
        var history = f.Game().ToArray();
        flow.Feed(history[0] with { Live = false });
        foreach (var row in history.Skip(1)) flow.Feed(row);
        Assert.False(flow.Active || flow.Completed);
        Assert.Empty(flow.Plays);
        Assert.Null(flow.Snapshot);
        flow.Feed(history[0] with { Seq = ++f.Seq });
        Assert.False(flow.Active);
        foreach(var row in f.Game()) flow.Feed(row);
        Assert.True(flow.Completed);
        Assert.Single(flow.Plays);
    }

    [Fact]
    public void ExpiryAtDeadline()
    {
        var flow=Open();
        flow.Feed(f.Reply());
        Assert.NotNull(flow.Suggestion);
        f.Now = TimeSpan.FromSeconds(5);
        Assert.Null(flow.Suggestion);
        flow.Feed(f.Cut());
        Assert.Equal(new PracticePlay(1,5,"1m",true,null,null),Assert.Single(flow.Plays));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LateOrIllegal(bool late)
    {
        var flow=Open();
        if (late) flow.Feed(f.Cut());
        flow.Feed(f.Reply(late ? "5mr" : "9s"));
        Assert.Null(flow.Suggestion);
        if (!late) flow.Feed(f.Cut());
        Assert.Null(Assert.Single(flow.Plays).Suggested);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Recovery(bool gap)
    {
        var flow=Open();
        flow.Feed(f.Cut());
        Assert.Single(flow.Plays);
        var pending = flow.Plays;
        if (gap) f.Seq++;
        flow.Feed(f.End());
        Assert.False(flow.Active || flow.Completed);
        Assert.Null(flow.Snapshot);
        Assert.Empty(flow.Plays);
        Assert.Empty(pending);
        Assert.Equal(0,flow.Hands);
        foreach(var row in f.Game()) flow.Feed(row);
        Assert.True(flow.Completed);
        Assert.Single(flow.Plays);
    }

    [Fact]
    public void RepeatedDrawRejectsEarlierStamp()
    {
        var flow=Open();
        flow.Feed(f.Reply("1m",false));
        Assert.False(flow.Suggestion!.Move.Tsumogiri);
        flow.Feed(f.Cut());
        for(int i=1;i<=3;i++)
        {
            int actor=(f.Self+i)%4;
            flow.Feed(f.Event(new { type="tsumo", actor, pai="?" }));
            flow.Feed(f.Event(new { type="dahai", actor, pai="9s", tsumogiri=true }));
        }
        flow.Feed(f.Draw());
        flow.Feed(f.Reply("1m",true,stamp:50));
        Assert.Null(flow.Suggestion);
        flow.Feed(f.Reply("1m",true));
        Assert.True(flow.Suggestion!.Move.Tsumogiri);
        flow.Feed(f.Cut());
        Assert.Equal(2,flow.Plays.Count);
        Assert.False(flow.Plays[0].SuggestedDrawn);
        Assert.True(flow.Plays[1].SuggestedDrawn);
    }

    [Fact]
    public void PreviousHandReplyCannotBind()
    {
        var flow = Open();
        flow.Feed(f.Cut());
        foreach (var row in f.FinishHand()) flow.Feed(row);
        flow.Feed(f.Hand(2));
        flow.Feed(f.Draw());
        flow.Feed(f.Reply(stamp: 35));
        Assert.Null(flow.Suggestion);
        flow.Feed(f.Reply());
        Assert.NotNull(flow.Suggestion);
    }

    [Fact]
    public void EarlyReplyBindsOnlyOnDraw()
    {
        var flow = new PracticeFlow("hanchan", f);
        flow.Feed(f.Start());
        flow.Feed(f.Hand());
        flow.Feed(f.Reply());
        Assert.Null(flow.Suggestion);
        flow.Feed(f.Draw());
        Assert.Equal("0m", flow.Suggestion!.Move.Tile!.Code);
        flow.Feed(new WebRow(RowKind.Reset, 2, 1, f.Now, false, default));
        Assert.Null(flow.Suggestion);
        Assert.False(flow.Active);
        Assert.Empty(flow.Plays);
    }

    [Fact]
    public void RejectInvalidFormat() =>
        Assert.Throws<ArgumentException>(() => new PracticeFlow("unknown", f));
}
