using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.WebFlow.Tests.Task602;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task604;

public sealed class MissTests
{
    private readonly PracticeFixture f = new() { Self = 2 };
    private readonly PracticeFlow flow;
    private object Draw => new { type = "tsumo", actor = f.Self, pai = "S" };

    public MissTests()
    {
        flow = new("hanchan", f);
        flow.Feed(f.Start());
        flow.Feed(f.Hand());
    }

    private void Reply(long stamp, int? seat = null) =>
        flow.Feed(new WebRow(RowKind.BotReaction, 1, ++f.Seq, f.Now, true,
            JsonSerializer.SerializeToElement(new { kind = "bot_reaction", actor_id = seat ?? f.Self,
                ts_ms = stamp, trigger = Draw,
                action = new { type = "dahai", actor = seat ?? f.Self, pai = "S", tsumogiri = true } })));

    private PracticeEvidence Cut()
    {
        flow.Feed(f.Event(new { type = "dahai", actor = f.Self, pai = "S", tsumogiri = true }));
        Assert.Null(flow.Suggestion);
        return flow.Evidence[^1];
    }

    private void Next()
    {
        foreach (int actor in new[] {3,0,1})
        {
            flow.Feed(f.Event(new { type = "tsumo", actor, pai = "?" }));
            flow.Feed(f.Event(new { type = "dahai", actor, pai = $"{actor+1}s", tsumogiri = true }));
        }
    }

    private void First(bool match = true)
    {
        flow.Feed(f.Event(Draw));
        if (match) Reply(31);
        Assert.Equal(match ? null : "no_match", Cut().MissReason);
        Next();
    }

    private void Ordered(bool early, int delta)
    {
        long stamp = (f.Seq + (early ? 2 : 1)) * 10 + delta;
        if (early) Reply(stamp);
        flow.Feed(f.Event(Draw));
        if (!early) Reply(stamp);
    }

    [Theory]
    [InlineData(true,true)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(false,false)]
    public void SecondSouthTwoMsEarly(bool early, bool firstMatched)
    {
        First(firstMatched);
        Ordered(early,-2);
        Assert.Null(flow.Suggestion);
        flow.MarkDisplayed();
        Assert.Equal(new PracticeEvidence("normal",null,null,null,false,null,0)
            { MissReason = "repeated_early" }, Cut());
        Assert.Null(flow.Plays[^1].Suggested);
        foreach (var row in f.FinishHand()) flow.Feed(row);
        flow.Feed(f.Hand(2));
        flow.Feed(f.Event(Draw));
        Assert.Equal("no_match", Cut().MissReason);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    [InlineData(false,true)]
    public void FirstEarlyAndValidRepeat(bool early, bool repeated)
    {
        if (repeated) First();
        Ordered(early,repeated ? 0 : -2);
        Assert.NotNull(flow.Suggestion);
        f.Now = TimeSpan.FromSeconds(5);
        Assert.Null(flow.Suggestion);
        var e = Cut();
        Assert.True(e.Expired);
        Assert.Null(e.MissReason);
        Assert.Equal("2z",e.Suggested);
        Assert.Null(flow.Plays[^1].Suggested);
    }

    [Fact]
    public void FreshReplySupersedesOnlyTheDiagnostic()
    {
        First();
        Ordered(false,-2);
        Assert.Null(flow.Suggestion);
        Reply(f.Seq * 10);
        Assert.NotNull(flow.Suggestion);
        Assert.Null(Cut().MissReason);
    }

    [Fact]
    public void WrongSeatAndLateDoNotExplainTheMiss()
    {
        First();
        flow.Feed(f.Event(Draw));
        Reply(f.Seq * 10 - 2, 1);
        f.Now = TimeSpan.FromSeconds(5);
        Reply(f.Seq * 10 - 12);
        Assert.Equal("no_match", Cut().MissReason);
    }

    [Fact]
    public void OtherDrawAndRecoveryAreIndependent()
    {
        First();
        Ordered(true,-2);
        Assert.Equal("repeated_early", Cut().MissReason);
        Next();
        flow.Feed(f.Draw());
        Assert.NotNull(flow.Snapshot!.Key);
        flow.Feed(f.Cut());
        Assert.Equal("no_match", flow.Evidence[^1].MissReason);
        Next();
        Ordered(false,-2);
        f.Seq++;
        flow.Feed(f.End());
        Assert.Empty(flow.Evidence);
        flow.Feed(f.Start());
        flow.Feed(f.Hand());
        Ordered(true,-2);
        Assert.Null(Cut().MissReason);
    }

    [Fact]
    public void CancelDropsBufferedReason()
    {
        First();
        Reply((f.Seq + 2) * 10 - 2);
        flow.SuspendReference();
        flow.Feed(f.Event(Draw));
        Assert.Equal("no_match", Cut().MissReason);
        Assert.Null(new PracticeEvidence("normal",null,null,null,false,null,0).MissReason);
    }
}
