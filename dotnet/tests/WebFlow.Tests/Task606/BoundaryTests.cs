using MahjongCodex.Domain;
using MahjongCodex.WebFlow.Tests.Task602;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task606;

public sealed class BoundaryTests
{
    readonly PracticeBoundary gate = new();
    readonly PracticeFixture f = new() { Self = 2 };
    long forwarded;
    bool Send(WebRow input)
    {
        if (!gate.Forward(input, out var row)) return false;
        Assert.Equal(++forwarded, row.Seq);
        if (row.Kind == RowKind.MjaiEvent) gate.Remember(row.Data.GetProperty("event"));
        return true;
    }

    void FirstHand(bool replay)
    {
        foreach (var row in new[] { f.Hand(), f.Draw(), f.Cut() }.Concat(f.FinishHand()))
            Assert.Equal(!replay, Send(row));
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public void WholeAndCurrentHandReplaySeveralTimes(string format)
    {
        var flow = new PracticeFlow(format, f) { PracticeOperations = true };
        void Accept(WebRow input)
        {
            Assert.True(gate.Forward(input, out var row));
            Assert.Equal(++forwarded, row.Seq);
            flow.Feed(row);
            if (row.Kind == RowKind.MjaiEvent) gate.Remember(row.Data.GetProperty("event"));
        }
        Accept(f.Start());
        Accept(f.Hand()); Accept(f.Draw()); Accept(f.Cut());
        foreach (var e in f.FinishHand()) Accept(e);
        Accept(f.Hand(2)); Accept(f.Draw()); Accept(f.Reply());
        Assert.NotNull(flow.Suggestion);
        for (int n = 1; n <= 3; n++)
        {
            Assert.False(Send(f.Start()));
            flow.SuspendReference();
            Assert.True(gate.Muted);
            Assert.Null(flow.Suggestion);
            if (n == 2) FirstHand(true);
            Assert.False(Send(f.Reply()));
            Assert.False(Send(f.Hand(2)));
            Assert.False(Send(f.Reply()));
            Assert.False(Send(f.Draw()));
            Assert.False(Send(f.Reply()));
            Assert.True(gate.Muted);
            Assert.Equal(n, gate.Recoveries);
        }
        Accept(f.Cut());
        Assert.True(gate.Muted);
        foreach (var e in f.FinishHand()) Accept(e);
        Accept(f.Hand(3));
        Accept(f.Draw());
        Assert.False(gate.Muted);
        Assert.False(Send(f.Reply(stamp: 5)));
        Accept(f.Reply());
        Assert.NotNull(flow.Suggestion);
        Accept(f.Cut());
        foreach (var e in f.FinishHand()) Accept(e);
        Accept(f.End());
        Assert.True(flow.Completed);
        Assert.Equal(3, flow.Hands);
        Assert.Equal(3, flow.Plays.Count);
        Assert.Equal(3, flow.Evidence.Count);
    }

    [Theory]
    [InlineData("seat")]
    [InlineData("same_scores")]
    [InlineData("different_draw")]
    [InlineData("partial")]
    [InlineData("nested")]
    [InlineData("gap")]
    [InlineData("history")]
    [InlineData("epoch")]
    [InlineData("reset")]
    public void DivergenceFailsClosed(string reason)
    {
        Send(f.Start()); FirstHand(false); Send(f.Hand(2)); Send(f.Draw());
        void Bad()
        {
            if (reason == "seat") { Send(f.Event(new {type="start_game",id=1})); return; }
            Send(f.Start());
            switch (reason)
            {
                case "same_scores": Send(f.Hand(3)); break;
                case "different_draw": Send(f.Hand(2)); Send(f.Event(new {type="tsumo",actor=2,pai="9s"})); break;
                case "partial": Send(f.Hand(2)); Send(f.Cut()); break;
                case "nested": Send(f.Start()); break;
                case "gap": f.Seq++; Send(f.Hand(2)); break;
                case "history": Send(f.Reply() with {Live=false}); break;
                case "epoch": Send(f.Hand(2) with {Epoch=2}); break;
                case "reset": Send(f.Hand(2) with {Kind=RowKind.Reset}); break;
            }
        }
        Assert.Throws<InvalidDataException>(Bad);
        Assert.True(gate.Muted);
        Assert.Equal(0, gate.Recoveries);
        Assert.Throws<InvalidDataException>(() => Send(f.Reply()));
    }

    [Fact]
    public void AmbiguousShortPrefixCannotReleaseFullReplay()
    {
        Send(f.Start()); FirstHand(false); Send(f.Hand()); Send(f.Draw());
        Assert.False(Send(f.Start()));
        Assert.False(Send(f.Hand()));
        Assert.False(Send(f.Draw()));
        Assert.True(gate.Muted);
        Assert.Equal(0, gate.Recoveries);
        Assert.False(Send(f.Reply()));
        Assert.False(Send(f.Cut()));
        foreach (var e in f.FinishHand()) Assert.False(Send(e));
        Assert.False(Send(f.Hand())); Assert.False(Send(f.Draw()));
        Assert.Equal(1, gate.Recoveries);
        Assert.True(gate.Muted);
    }

    [Fact]
    public void IncompleteReplayDoesNotResumeOrCount()
    {
        Send(f.Start()); FirstHand(false); Send(f.Hand(2)); Send(f.Draw()); Send(f.Cut());
        Assert.False(Send(f.Start()));
        Assert.False(Send(f.Hand(2)));
        Assert.False(Send(f.Draw()));
        Assert.False(Send(f.Reply()));
        Assert.Equal(0, gate.Recoveries);
        Assert.True(gate.Muted);
        Assert.False(Send(f.Cut()));
        Assert.Equal(1, gate.Recoveries);
        Assert.False(Send(f.Reply()));
        Assert.True(gate.Muted);
    }

    [Fact]
    public void OrphansQuarantinedAndOnlyNewReactionCanResume()
    {
        Assert.False(Send(f.Cut())); Assert.False(Send(f.Reply()));
        Send(f.Start()); Send(f.Hand()); Send(f.Draw());
        Assert.True(gate.Muted);
        Assert.False(Send(f.Reply()));
        Send(f.Cut());
        foreach (var e in f.FinishHand()) Send(e);
        Send(f.Hand(2));
        Send(f.Event(new {type="tsumo",actor=1,pai="?"}));
        Assert.True(gate.Muted);
        Send(f.Event(new {type="dahai",actor=1,pai="S",tsumogiri=true}));
        Assert.False(gate.Muted);
        Assert.False(Send(f.Reply(stamp: 1)));
        Assert.Equal(1,gate.Recoveries);
    }
}
