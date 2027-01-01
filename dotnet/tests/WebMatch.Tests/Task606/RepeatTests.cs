using System.Text.Json;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.WebMatch.Tests.Task606;

public sealed class RepeatTests
{
    readonly Matcher matcher = new();
    readonly TableSession session = new(TableSourceKind.AkagiLog, 1);
    static readonly object Discard = new {type="dahai",actor=3,pai="3m",tsumogiri=true};
    static readonly object Draw = new {type="tsumo",actor=0,pai="9p"};
    static readonly object Pass = new {type="none"};
    static readonly object Cut = new {type="dahai",actor=0,pai="9p",tsumogiri=true};

    static WebRow Start(long seq,long stamp,object trigger) => new(RowKind.MjaiEvent,1,seq,default,true,
        JsonSerializer.SerializeToElement(new {kind="mjai_event",ts_ms=stamp,@event=trigger}));
    static WebRow Reply(long seq,long stamp,object trigger,object action) => new(RowKind.BotReaction,1,seq,default,true,
        JsonSerializer.SerializeToElement(new {kind="bot_reaction",ts_ms=stamp,actor_id=0,trigger,action}));

    TableSnapshot Window(long seq,bool repeated=false,bool draw=false,bool progress=true,string hand="h")
    {
        string[] tiles="1m 2m 4m 5m 6m 7m 1p 2p 3p 1s 2s 3s 4z".Split(' ');
        var state=State.FromJson(JsonSerializer.Serialize(new {
            match_format="hanchan",round_wind="E",round_number=1,honba=0,sticks=0,
            self=0,dealer=3,scores=new[]{25000,25000,25000,25000},
            hand=draw?tiles.Append("9p"):tiles,draw=draw?"9p":null,dora_indicators=new[]{"9s"},
            discards=new string[][]{[],[],[],repeated?["3m","3m"]:["3m"]},
            melds=new object[][]{[],[],[],[]}
        }));
        List<Event> prefix=[];
        void Add(int actor,string kind,object payload)=>prefix.Add(Event.FromJson(JsonSerializer.Serialize(new {
            match_id="game",hand_id=hand,seq=prefix.Count,actor,kind,payload
        })));
        Add(3,"discard",new {tile="3m",tsumogiri=true});
        if (draw) Add(0,"draw",new {tile="9p"});
        if (repeated)
        {
            if(progress) Add(3,"draw",new {tile=(string?)null});
            Add(3,"discard",new {tile="3m",tsumogiri=true});
        }
        var pass=Domain.Action.FromJson("""{"id":"pass","kind":"pass"}""");
        var chi=Domain.Action.FromJson("""{"id":"chi","kind":"chi","target":3,"tile":"3m","consumed":["1m","2m"]}""");
        var cut=Domain.Action.FromJson("""{"id":"cut","kind":"discard","tile":"9p","tsumogiri":true}""");
        return new(session,seq,SyncStatus.Synchronized,true,state,prefix,true,$"game/{hand}/{seq}",
            new LegalActions(draw?[cut]:[pass,chi],true,[]),TimeSpan.FromSeconds(5));
    }

    TableSnapshot First(bool answered=true)
    {
        var window=Window(1);
        Assert.Null(matcher.Feed(Start(1,100,Discard),window,default));
        if(answered) Assert.Equal("pass",matcher.Feed(Reply(2,110,Discard,Pass),window,default)?.Value.ActionId);
        return window;
    }

    [Theory]
    [InlineData("normal",true)]
    [InlineData("unresolved",false)]
    [InlineData("no_progress",false)]
    [InlineData("stale_trigger",false)]
    [InlineData("stale_reply",false)]
    [InlineData("expired",false)]
    public void RepeatedOpponentDiscard(string scenario,bool accepted)
    {
        First(scenario!="unresolved");
        var next=Window(4,repeated:true,progress:scenario!="no_progress");
        matcher.Feed(Start(3,120,new {type="tsumo",actor=3,pai="?"}),null,default);
        matcher.Feed(Start(4,scenario=="stale_trigger"?110:130,Discard),next,default);
        var result=matcher.Feed(Reply(5,scenario=="stale_reply"?129:135,Discard,Pass),next,
            scenario=="expired"?next.Deadline:default);
        Assert.Equal(accepted,result!=null);
        Assert.Null(matcher.Feed(Reply(6,136,Discard,Pass),next,next.Deadline));
    }

    [Theory]
    [InlineData("fresh",true)]
    [InlineData("old_stamp",false)]
    [InlineData("expired",false)]
    [InlineData("cross_hand",false)]
    [InlineData("changed",false)]
    [InlineData("cancel",false)]
    [InlineData("history",false)]
    public void AdjacentEarlyReply(string scenario,bool accepted)
    {
        var prior=First();
        if(scenario=="cancel")matcher.Cancel();
        var early=Reply(3,scenario=="old_stamp"?110:119,Draw,Cut) with {Live=scenario!="history"};
        Assert.Null(matcher.Feed(early,scenario=="changed"?Window(1):prior,default));
        var next=Window(4,draw:true,hand:scenario=="cross_hand"?"other":"h");
        var result=matcher.Feed(Start(4,120,Draw),next,TimeSpan.FromMilliseconds(scenario=="expired"?500:499));
        Assert.Equal(accepted?"cut":null,result?.Value.ActionId);
    }
}
