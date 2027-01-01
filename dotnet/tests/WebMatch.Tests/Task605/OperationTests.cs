using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.WebStream;
using Xunit;

namespace MahjongCodex.WebMatch.Tests.Task605;

public sealed class OperationTests
{
    private static readonly TableSession Session = new(TableSourceKind.AkagiLog, 1);
    private static readonly object Other = new { type = "dahai", actor = 3, pai = "5mr", tsumogiri = false };
    private static readonly object Draw = new { type = "tsumo", actor = 0, pai = "5mr" };
    private static readonly object Pass = new { kind = "pass", id = "pass" };
    private static readonly object Win = new { kind = "ron", id = "win", target = 3 };

    // Domain validates each legal action against the visible tiles. No rules engine or model.
    private static TableSnapshot Window(string kind, object payload, string tiles, object[] choices,
        object? meld = null, bool complete = true, long seq = 1)
    {
        bool own = kind == "draw";
        var state = State.FromJson(JsonSerializer.Serialize(new
        {
            match_format = "hanchan", round_wind = "E", round_number = 1, honba = 0, sticks = 0,
            self = 0, dealer = 0, scores = new[] {25000,25000,25000,25000}, hand = tiles.Split(' '),
            draw = own ? "0m" : null, dora_indicators = new[] {"9s"},
            discards = new string[][] { [], [], [], kind == "discard" ? ["0m"] : [] },
            melds = new object[][] { meld == null ? [] : [meld], [], [], [] }
        }));
        var e = Event.FromJson(JsonSerializer.Serialize(new
        {
            match_id = "game", hand_id = "hand", seq = 0, actor = own ? 0 : 3, kind, payload
        }));
        LegalActions legal = new([.. choices.Select(a => Domain.Action.FromJson(JsonSerializer.Serialize(a)))],
            complete, []);
        return new(Session, seq, SyncStatus.Synchronized, true, state, [e], true,
            "game/hand/1", legal, TimeSpan.FromSeconds(5));
    }

    private static WebRow Start(object trigger, long seq = 1) => new(RowKind.MjaiEvent, 1, seq, default, true,
        JsonSerializer.SerializeToElement(new {kind="mjai_event",ts_ms=10,@event=trigger}));
    private static WebRow Reply(object trigger, object action, long seq = 2) =>
        new(RowKind.BotReaction, 1, seq, default, true,
            JsonSerializer.SerializeToElement(new {kind="bot_reaction",ts_ms=12,actor_id=0,trigger,action}));
    private static string? Bind(TableSnapshot window, object trigger, object action, int ms = 0)
    {
        var m = new Matcher();
        Assert.Null(m.Feed(Start(trigger),window,default));
        return m.Feed(Reply(trigger,action),window,TimeSpan.FromMilliseconds(ms))?.Value.ActionId;
    }

    private static TableSnapshot Calls(bool complete = true, long seq = 1) =>
        Window("discard", new {tile="0m",tsumogiri=false},"3m 4m 5m 5m 5m 6m 1p 2p 3p 1s 2s 3s 4z",
            [Pass,
                new {id="low",kind="chi",target=3,tile="0m",consumed=new[]{"3m","4m"}},
                new {id="mid",kind="chi",target=3,tile="0m",consumed=new[]{"4m","6m"}},
                new {id="pon",kind="pon",target=3,tile="0m",consumed=new[]{"5m","5m"}},
                new {id="kan",kind="daiminkan",target=3,tile="0m",consumed=new[]{"5m","5m","5m"}}],
            complete:complete,seq:seq);

    [Fact]
    public void DiscardCallsRequireUniqueCoordinates()
    {
        var t = Calls();
        Assert.Equal("low",Bind(t,Other,new {type="chi",consumed=new[]{"4m","3m"}}));
        Assert.Equal("mid",Bind(t,Other,new {type="chi",target=3,pai="5mr",consumed=new[]{"4m","6m"}}));
        Assert.Equal("pon",Bind(t,Other,new {type="pon"}));
        Assert.Equal("kan",Bind(t,Other,new {type="daiminkan",target=3,consumed=new[]{"5m","5m","5m"}}));
        Assert.Equal("pass",Bind(t,Other,new {type="none"}));
        Assert.Null(Bind(t,Other,new {type="chi",target=3}));
        Assert.Null(Bind(t,Other,new {type="pon",target=2}));
        Assert.Null(Bind(t,Other,new {type="pon",actor=3}));
        Assert.Null(Bind(t,Other,new {type="pon",pai="5m"}));
        Assert.Null(Bind(t,Other,new {type="daiminkan",consumed=new[]{"5mr","5m","5m"}}));
        Assert.Null(Bind(t,Other,new {type="none",target=3}));
    }

    [Fact]
    public void WinsCheckTileEvenWhenLegalActionOmitsIt()
    {
        var t = Window("discard",new {tile="0m",tsumogiri=false},
            "3m 4m 2p 3p 4p 2s 3s 4s 6s 7s 8s 4z 4z",[Win,Pass]);
        Assert.Equal("win",Bind(t,Other,new {type="hora",pai="5mr"}));
        Assert.Null(Bind(t,Other,new {type="hora",pai="5m"}));
        Assert.Null(Bind(t,Other,new {type="hora",target=0}));
        var draw = Window("draw",new {tile="0m"},"0m 3m 4m 2p 3p 4p 2s 3s 4s 6s 7s 8s 4z 4z",
            [new {id="win",kind="tsumo",target=0}]);
        Assert.Equal("win",Bind(draw,Draw,new {type="hora"}));
        Assert.Null(Bind(draw,Draw,new {type="hora",target=3}));
        Assert.Null(Bind(draw,Draw,new {type="hora",pai="5m"}));
    }

    [Fact]
    public void OwnKansKeepExactConsumedMultiset()
    {
        var closed = Window("draw",new {tile="0m"},"0m 5m 5m 5m 1p 2p 3p 1s 2s 3s 4z 4z 7s 8s",
            [new {id="a",kind="ankan",consumed=new[]{"0m","5m","5m","5m"}}]);
        Assert.Equal("a",Bind(closed,Draw,new {type="ankan",consumed=new[]{"5m","5mr","5m","5m"}}));
        Assert.Null(Bind(closed,Draw,new {type="ankan",consumed=new[]{"5m","5m","5m","5m"}}));
        var added = Window("draw",new {tile="0m"},"0m 1p 2p 3p 1s 2s 3s 4z 4z 7s 8s",
            [new {id="k",kind="kakan",tile="0m",consumed=new[]{"5m","5m","5m"}}],
            new {kind="pon",target=3,tile="5m",consumed=new[]{"5m","5m"}});
        Assert.Equal("k",Bind(added,Draw,new {type="kakan",pai="5mr"}));
        Assert.Null(Bind(added,Draw,new {type="kakan",pai="5m"}));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RobbingKanUsesExactTrigger(bool closed)
    {
        object trigger = closed ? new {type="ankan",actor=3,consumed=new[]{"E","E","E","E"}} :
            new {type="kakan",actor=3,pai="5mr",consumed=new[]{"5m","5m","5m"}};
        object payload = closed ? new {consumed=new[]{"1z","1z","1z","1z"}} :
            new {tile="0m",consumed=new[]{"5m","5m","5m"}};
        var t = Window(closed?"ankan":"kakan",payload,closed ?
            "1m 9m 1s 9s 1p 9p 2z 3z 4z 5z 6z 7z 7z" : "3m 4m 2p 3p 4p 2s 3s 4s 6s 7s 8s 4z 4z",[Win,Pass]);
        Assert.Equal("win",Bind(t,trigger,new {type="hora",target=3,pai=closed?"E":"5mr"}));
        Assert.Null(Bind(t,trigger,new {type="hora",target=3,pai="5m"}));
        Assert.Equal("pass",Bind(t,trigger,new {type="none"}));
    }

    [Fact]
    public void SpecialResponsesRespectWindows()
    {
        var t=Calls();
        var pon=new {type="pon"};
        Assert.Null(Bind(Calls(false),Other,pon));
        Assert.Null(Bind(t,Other,pon,5000));
        var m=new Matcher();
        m.Feed(Start(Other),t,default);
        Assert.Null(m.Feed(Reply(Other,pon) with {Live=false},t,default));
        Assert.Null(m.Feed(Reply(Other,pon,3),t,t.Deadline));
        var early=Calls(seq:2);
        m.Reset();
        Assert.Null(m.Feed(Reply(Other,pon,1),null,default));
        Assert.Equal("pon",m.Feed(Start(Other,2),early,default)?.Value.ActionId);
        Assert.Null(m.Feed(Reply(Other,pon,3),early,default));
    }

    [Fact]
    public void ReachNeedsUniqueTileAndCut()
    {
        var choices = new object[] {
            new {kind="riichi",id="red",tile="0m",tsumogiri=true},
            new {kind="riichi",id="other",tile="3m",tsumogiri=false}
        };
        TableSnapshot Own(object[] legal) => Window("draw",new {tile="0m"},
            "0m 3m 4m 2p 3p 4p 2s 3s 4s 6s 7s 8s 4z 4z",legal);
        Assert.Equal("red",Bind(Own([choices[0]]),Draw,new {type="reach"}));
        var t = Own(choices);
        Assert.Null(Bind(t,Draw,new {type="reach"}));
        Assert.Equal("other",Bind(t,Draw,new {type="reach",pai="3m"}));
        Assert.Null(Bind(t,Draw,new {type="reach",pai="3m",tsumogiri=true}));
        Assert.Null(Bind(t,Draw,new {type="reach",pai="5mr",target=1}));
    }

    [Fact]
    public async Task ProjectedRepliesCannotLoseContradictoryFields()
    {
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while (repo.Name != "dotnet") repo = repo.Parent!;
        string folder = Path.Combine(repo.Parent!.FullName,"scratch","logs",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder,"inspector.jsonl");
        try
        {
            File.WriteAllBytes(path,[]);
            await using var tail = new Tail(path);
            string Line(object action,object? trigger=null) => JsonSerializer.Serialize(new {
                kind="bot_reaction",ts_ms=12,actor_id=0,trigger=trigger??Draw,action,private_note="hidden"
            }) + "\n";
            File.AppendAllText(path,
                Start(new {type="start_game",id=0}).Data.GetRawText()+"\n"+
                Line(new {type="reach",pai="3m",tsumogiri=false})+
                Line(new {type="reach",pai="5mr",tsumogiri=true})+
                Line(new {type="reach",pai="5mr",target=2})+
                Line(new {type="hora",pai="5m"})+
                Line(new {type="hora",pai="5mr"})+
                Line(new {type="hora"},new {type="tsumo",actor=0,pai="5mr",target=1})+
                Line(new {type="chi",consumed=new[]{"3m","4m"}},Other));
            var rows=await tail.PollAsync(default,default);
            Assert.Equal(7,rows.Length);
            var t=Window("draw",new {tile="0m"},"0m 3m 4m 2p 3p 4p 2s 3s 4s 6s 7s 8s 4z 4z",
                [new {kind="riichi",id="red",tile="0m",tsumogiri=true},
                 new {kind="riichi",id="other",tile="3m",tsumogiri=false},
                 new {kind="tsumo",id="win",target=0}]);
            string?[] expected=["other","red",null,null,"win","low"];
            for(int i=1;i<rows.Length;i++)
            {
                var m=new Matcher();
                var window=i==6?Calls():t;
                Assert.DoesNotContain("hidden",rows[i].Data.GetRawText());
                m.Feed(Start(i==6?Other:Draw),window,default);
                Assert.Equal(expected[i-1],m.Feed(rows[i] with {Seq=2},window,default)?.Value.ActionId);
            }
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(folder);
        }
    }
}
