using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.WebFlow.Tests.Task602;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task607;

public sealed class BetweenTests
{
    readonly PracticeBoundary boundary = new();
    readonly PracticeFixture f = new();
    static readonly int[] Flat = [25000,25000,25000,25000];
    static readonly int[] Zero = [0,0,0,0];
    long output;

    bool Send(WebRow input)
    {
        if (!boundary.Forward(input, out var row)) return false;
        Assert.Equal(++output, row.Seq);
        if (row.Kind == RowKind.MjaiEvent) boundary.Remember(row.Data.GetProperty("event"));
        return true;
    }

    WebRow Hand(int number = 2, int dealer = 1, int honba = 1, int sticks = 0,
        int[]? scores = null, string wind = "E", bool ready = false)
    {
        string[] tiles = ready ? ["1m","2m","3m","4m","5m","6m","1s","2s","3s","1p","2p","3p","P"] :
            ["1m","2m","4m","5mr","8m","3p","4p","6p","9p","6s","7s","P","P"];
        return f.Event(new { type="start_kyoku",bakaze=wind,kyoku=number,oya=dealer,
            honba,kyotaku=sticks,scores=scores??Flat,dora_marker="9p",
            tehais=Enumerable.Range(0,4).Select(i=>i==0 ? tiles : Enumerable.Repeat("?",13).ToArray()) });
    }

    void DrawnHand(int count = 70, bool ready = false, string result = "exhaustive", bool reach = false)
    {
        Send(f.Start());
        Send(Hand(1,0,0,ready:ready));
        var wall = (from suit in "mps" from i in Enumerable.Range(1,9) select $"{i}{suit}")
            .Concat(["E","S","W","N","P","F","C"]).ToArray();
        for (int n=0;n<count;n++)
        {
            int actor = n % 4;
            string tile = n < 68 ? wall[n % 34] : n==68 ? "E" : "S";
            Send(f.Event(new { type="tsumo",actor,pai=actor==0 ? tile : "?" }));
            if (reach && n == 1) Send(f.Event(new { type="reach",actor }));
            Send(f.Event(new { type="dahai",actor,pai=tile,tsumogiri=true }));
            if (reach && n == 1) Send(f.Event(new { type="reach_accepted",actor }));
        }
        if (reach) Send(f.Event(new { type="ryukyoku",deltas=new[]{-1000,3000,-1000,-1000} }));
        else Send(f.Event(new { type="ryukyoku",reason=result,scores=Flat,deltas=Zero }));
        Send(f.Event(new { type="end_kyoku" }));
    }

    void Reconnect()
    {
        Assert.False(Send(f.Start()));
        Assert.False(boundary.BetweenHandsResume);
        Assert.True(boundary.Muted);
        Assert.False(Send(f.Reply()));
        Assert.Equal(0,boundary.Recoveries);
    }

    [Fact]
    public void ExhaustionRotatesAndFlagsOnlyOneCall()
    {
        DrawnHand();
        Assert.False(Send(f.Reply()));
        Reconnect();
        Assert.True(Send(Hand()));
        Assert.True(boundary.BetweenHandsResume);
        Assert.True(boundary.Muted);
        Assert.Equal(1,boundary.Recoveries);
        Assert.False(Send(f.Reply()));
        Assert.False(boundary.BetweenHandsResume);
        Assert.True(Send(f.Event(new { type="tsumo",actor=1,pai="?" })));
        Assert.True(boundary.Muted);
        Assert.True(Send(f.Event(new { type="dahai",actor=1,pai="5p",tsumogiri=true })));
        Assert.False(boundary.Muted);
        Assert.False(Send(f.Reply(stamp:10)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void AcceptedStickSurvivesDraw(int sticks, bool allowed)
    {
        DrawnHand(reach:true);
        Reconnect();
        var next = Hand(sticks:sticks,scores:[24000,27000,24000,24000]);
        if (allowed) Assert.True(Send(next));
        else Assert.Throws<InvalidDataException>(()=>Send(next));
    }

    [Fact]
    public void AllReadyMeansDealerRepeats()
    {
        DrawnHand(ready:true);
        Reconnect();
        Assert.True(Send(Hand(1,0,1)));
        Assert.True(boundary.BetweenHandsResume);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("abort")]
    [InlineData("dealer")]
    [InlineData("number")]
    [InlineData("wind")]
    [InlineData("honba")]
    [InlineData("sticks")]
    [InlineData("points")]
    [InlineData("repeat")]
    [InlineData("terminal")]
    [InlineData("seat")]
    public void BadRecoveryIsFatal(string fault)
    {
        DrawnHand(fault=="short"?69:70,result:fault=="abort"?"four_winds":"exhaustive");
        void Bad()
        {
            if(fault=="seat"){Send(f.Event(new {type="start_game",id=1}));return;}
            Reconnect();
            Send(fault switch {
                "dealer"=>Hand(dealer:0), "number"=>Hand(number:3), "wind"=>Hand(wind:"S"),
                "honba"=>Hand(honba:0), "sticks"=>Hand(sticks:1), "points"=>Hand(scores:[24000,26000,25000,25000]),
                "repeat"=>Hand(1,0,1), "terminal"=>f.End(), _=>Hand()
            });
        }
        Assert.Throws<InvalidDataException>(Bad);
        Assert.True(boundary.Muted);
        Assert.False(boundary.BetweenHandsResume);
        Assert.Equal(0,boundary.Recoveries);
        Assert.Throws<InvalidDataException>(()=>Send(f.Reply()));
    }

    [Fact]
    public void FullReplayStillRequiresEveryEvent()
    {
        Send(f.Start()); Send(f.Hand()); Send(f.Draw()); Send(f.Cut());
        foreach(var e in f.FinishHand())Send(e);
        Reconnect();
        Assert.False(Send(f.Hand())); Assert.False(Send(f.Draw())); Assert.False(Send(f.Cut()));
        foreach(var e in f.FinishHand())Assert.False(Send(e));
        Assert.Equal(1,boundary.Recoveries);
        Assert.False(boundary.BetweenHandsResume);
    }

    [Theory]
    [InlineData("win")]
    [InlineData("terminal")]
    [InlineData("dealer")]
    [InlineData("deduct_twice")]
    [InlineData("wrong_pool")]
    [InlineData("mismatch")]
    [InlineData("missing")]
    [InlineData("wrong_final")]
    public void ReachPaymentAndWindTransition(string scenario)
    {
        bool dealer = scenario=="dealer";
        Send(f.Start()); Send(Hand(4,3,0));
        Send(f.Event(new {type="tsumo",actor=3,pai="?"}));
        Send(f.Event(new {type="reach",actor=3}));
        Send(f.Event(new {type="dahai",actor=3,pai="E",tsumogiri=true}));
        Send(f.Event(new {type="reach_accepted",actor=3,scores=new[]{25000,25000,25000,24000},deltas=new[]{0,0,0,-1000}}));
        Send(f.Draw()); Send(f.Cut());
        int[] end = dealer ? [22000,25000,25000,28000] : [22000,29000,25000,24000];
        int[] delta = dealer ? [-3000,0,0,4000] : [-3000,4000,0,0];
        if (scenario=="missing") Send(f.Event(new {type="hora",actor=1,target=0}));
        else Send(f.Event(new {type="hora",actor=dealer?3:1,target=0,deltas=delta,scores=scenario=="mismatch"?Flat:end}));
        Send(f.Event(new {type="end_kyoku"}));
        Reconnect();
        WebRow next = scenario switch {
            "terminal" or "wrong_final"=>f.Event(new {type="end_game",scores=scenario=="terminal"?end:Flat}),
            "dealer"=>Hand(4,3,1,scores:end),
            _=>Hand(1,0,0,scenario=="wrong_pool"?1:0,scenario=="deduct_twice"?[22000,29000,25000,23000]:end,"S")
        };
        if (scenario is "win" or "dealer" or "terminal")
        {
            Assert.True(Send(next));
            Assert.Equal(scenario!="terminal",boundary.BetweenHandsResume);
            Assert.Equal(1,boundary.Recoveries);
        }
        else Assert.Throws<InvalidDataException>(()=>Send(next));
    }
}
