using Xunit;
using static MahjongCodex.Replay.PracticeJournal;

namespace MahjongCodex.Replay.Tests;

public sealed class PracticeRecoveryTests : IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,
        "../../../../../../scratch", $"task408-{Guid.NewGuid():N}")).FullName;
    private readonly Guid id = Guid.NewGuid();
    private string Checkpoint => Path.Combine(root, "practice-checkpoints-v1", $"{id:N}.mcp");
    private string Formal => Path.Combine(root, "practice-journal-v1");
    public void Dispose() => Directory.Delete(root, true);

    private static PracticeRound Round(int n) => new("E", n, n-1, [25000,25000,25000,25000], null, "unknown");
    private static PracticeDetail Detail => new("normal", 20, false, 40, 80, ["1s","0m"], "0m", ["1z"]);
    private static PracticeOperation Action(int hand, long seq) => new(hand,seq,seq+2,"tsumo",0,"0m","choice",
        ["discard:1s:hand","discard:0m:draw"],"discard:1s:hand","discard:0m:draw","observed",20,40,80);
    private static PracticeGame Live => new("east_only",1,[new(1,5,"0m",true,"1s",false)])
    {
        Details=[Detail], Operations=[Action(1,3)], Rounds=[Round(1)], Recoveries=1
    };
    private static PracticeGame Full
    {
        get
        {
            var d = Detail with { MatchMs=1, DisplayMs=3, ThinkMs=90 };
            var op = Action(1,3) with { Suggested="discard:0m:draw", MatchMs=1, DisplayMs=3, ElapsedMs=90 };
            return new("east_only",2,[new(1,5,"0m",true,"0m",true),new(2,15,"0m",true,"1s",false)])
            {
                Details=[d,d], Operations=[op,Action(2,13)],
                Rounds=[Round(1) with { Result="draw", EndScores=Round(2).Scores },Round(2) with { Result="win" }]
            };
        }
    }

    [Fact]
    public void MergesEvidenceNotAdviceAndKeepsOtherSessions()
    {
        var other = Guid.NewGuid();
        SaveCheckpoint(root,other,Live);
        SaveCheckpoint(root,id,Live);
        Assert.Equal(1,Save(root,Live));
        Assert.Null(Open(root,1)!.LiveOperations);
        var slot = SaveRecovered(root,id,Full);
        Assert.Equal(2,slot);
        var game = Open(root,slot)!;
        Assert.Equal(1,game.LivePlays);
        Assert.Equal(1,game.LiveOperations);
        Assert.Equal(Live.Plays[0],game.Plays[0]);
        Assert.Equal(40,game.Details![0].DisplayMs);
        Assert.Equal(20,game.Operations![0].MatchMs);
        Assert.Equal("discard:1s:hand",game.Operations[0].Suggested);
        Assert.Null(game.Details[1].DisplayMs);
        Assert.Null(game.Operations[1].DisplayMs);
        Assert.Equal(20,game.Operations[1].MatchMs);
        Assert.Equal(other, Assert.Single(Checkpoints(root)));
        Assert.Throws<InvalidDataException>(()=>SaveRecovered(root,id,Full));
        SaveCheckpoint(root,id,Live);
        Assert.Equal(slot,SaveRecovered(root,id,Full));
        Assert.Equal(2,History(root).Count);
        Assert.Throws<InvalidDataException>(()=>Save(root,game));
        Assert.Throws<InvalidDataException>(()=>SaveCheckpoint(root,id,game));
    }

    [Fact]
    public void PendingOpportunityIsCheckedButNotCountedAsLive()
    {
        var pending = Action(2,13) with { EndSeq=14, Actual=null, Outcome="unknown" };
        var checkpoint = Live with { Hands=2, Operations=[Action(1,3),pending], Rounds=[Full.Rounds![0], Round(2)] };
        SaveCheckpoint(root,id,checkpoint);
        foreach (var bad in new[]{pending with{EndSeq=16},pending with{Tile="9p"},pending with{Actor=1}})
        {
            SaveCheckpoint(root,id,checkpoint with {Operations=[Action(1,3),bad]});
            Assert.Throws<InvalidDataException>(()=>SaveRecovered(root,id,Full));
        }
        SaveCheckpoint(root,id,checkpoint);
        var merged = Open(root,SaveRecovered(root,id,Full))!;
        Assert.Equal(1,merged.LiveOperations);
        Assert.Equal("observed",merged.Operations![1].Outcome);
        Assert.Null(merged.Operations[1].DisplayMs);
    }

    [Fact]
    public void EmptyOpeningAndResultMarker()
    {
        SaveCheckpoint(root,id,Live with { Plays=[], Details=[], Operations=null });
        var g = Open(root,SaveRecovered(root,id,Full))!;
        Assert.Equal(0,g.LivePlays);
        Assert.Equal(0,g.LiveOperations);
        Assert.All(g.Details!,d=>Assert.Null(d.DisplayMs));
        var result = new PracticeOperation(1,6,6,"ryukyoku",-1,null,"result",[],null,null,"unknown",null,null,0);
        var done = Live with { Rounds=[Full.Rounds![0]], Operations=[Action(1,3),result] };
        var b = Guid.NewGuid();
        SaveCheckpoint(root,b,done);
        var full = Full with { Operations=[Action(1,3),result,Action(2,13)] };
        Assert.Equal(2,Open(root,SaveRecovered(root,b,full))!.LiveOperations);
    }

    [Fact]
    public void ConflictingPrefixLeavesCheckpointAndHistoryUntouched()
    {
        SaveCheckpoint(root,id,Live);
        var original=File.ReadAllBytes(Checkpoint);
        var f=Full;
        var d=f.Details![0];
        var a=f.Operations![0];
        var p=f.Plays[0];
        var r=f.Rounds![0];
        foreach(var bad in new[]{
            f with { Self=1 },f with { Format="hanchan" },f with { LivePlays=1 },
            f with { Rounds=[r with {Scores=[24000,26000,25000,25000]},f.Rounds[1]] },
            f with { Rounds=[r with {Honba=1},f.Rounds[1]] },
            f with { Rounds=[r,Round(2)] },
            f with { Plays=[p with {Played="1s",Drawn=false},f.Plays[1]] },
            f with { Plays=[p with {Seq=6},f.Plays[1]] },
            f with { Details=[d with {Tiles=["2s","0m"]},d] },
            f with { Details=[d with {Dora=["2z"]},d] },
            f with { Operations=[a with {Actual="discard:1s:hand"},f.Operations[1]] },
            f with { Operations=[a with {EndSeq=6},f.Operations[1]] },
            f with { Operations=null }
        })
            Assert.Throws<InvalidDataException>(()=>SaveRecovered(root,id,bad));
        Assert.Empty(History(root));
        Assert.Equal(original,File.ReadAllBytes(Checkpoint));
    }

    [Fact]
    public void CleanupFailureAndReplayCannotPublishTwice()
    {
        SaveCheckpoint(root,id,Live);
        using (File.Open(Checkpoint, FileMode.Open,FileAccess.Read,FileShare.Read))
            Assert.True(Record.Exception(()=>SaveRecovered(root,id,Full)) is IOException or UnauthorizedAccessException);
        Assert.Single(History(root));
        Assert.NotNull(OpenCheckpoint(root,id));
        Assert.Equal(1,SaveRecovered(root,id,Full));
        Assert.Null(OpenCheckpoint(root,id));
        SaveCheckpoint(root,id,Live);
        Assert.Throws<InvalidDataException>(()=>SaveRecovered(root,id,Full with { Recoveries=9 }));
        Assert.Single(History(root));
        Assert.NotNull(OpenCheckpoint(root,id));
    }

    [Fact]
    public async Task ConcurrentSameIdPublishesOnce()
    {
        SaveCheckpoint(root,id,Live);
        var results = await Task.WhenAll(Enumerable.Range(0,6).Select(_=>Task.Run(()=>
        {
            try { return SaveRecovered(root,id,Full); }
            catch(Exception ex) when(ex is InvalidDataException or IOException or UnauthorizedAccessException){return -1;}
        })));
        Assert.Single(results,i=>i==1);
        Assert.Single(History(root));
        Assert.Null(OpenCheckpoint(root,id));
    }

    [Fact]
    public void NeverBackfillsEarlierPlaysOrWindows()
    {
        var settled=Live with { Rounds=[Full.Rounds![0]] };
        SaveCheckpoint(root,id,settled);
        var earlyPlay=Full with { Plays=[Full.Plays[0],Full.Plays[1] with {Hand=1}] };
        Assert.Throws<InvalidDataException>(()=>SaveRecovered(root,id,earlyPlay));
        var later=Action(1,8) with {EndSeq=11};
        var checkpoint=Live with { Operations=[Action(1,3),later] };
        SaveCheckpoint(root,id,checkpoint);
        var inserted=earlyPlay with { Plays=[Full.Plays[0],Full.Plays[1] with {Hand=1,Seq=9}],
            Operations=[Action(1,3),later] };
        Assert.Throws<InvalidDataException>(()=>SaveRecovered(root,id,inserted));
        var other=Live with { Operations=null };
        SaveCheckpoint(root,id,other);
        Assert.Throws<InvalidDataException>(()=>SaveRecovered(root,id,Full));
        Assert.Empty(History(root));
        Assert.NotNull(OpenCheckpoint(root,id));
    }

    [Fact]
    public void CallAndDiscardWindowCanShareOneInput()
    {
        var call = new PracticeOperation(1,7,8,"dahai",3,"2p","choice",
            ["pass","chi:2p:3:1p3p"],null,"chi:2p:3:1p3p","observed",null,null,30);
        var discard = new PracticeOperation(1,8,10,"chi",0,"2p","forced",
            ["discard:1s:hand"],null,"discard:1s:hand","observed",null,null,30);
        var cp = Live with {Operations=[Action(1,3),call]};
        var rebuilt = Full with {Operations=[Action(1,3),call,discard,Action(2,13)],
            Plays=[Full.Plays[0],new(1,10,"1s",false,null,null),Full.Plays[1]],
            Details=[Detail, new("normal",null,false,null,30,["1s","2s"],null,[]),Detail]};
        SaveCheckpoint(root,id,cp);
        Assert.Equal(2,Open(root,SaveRecovered(root,id,rebuilt))!.LiveOperations);
    }

    [Fact]
    public void InterruptedReservationCanRelocateOnlyAfterVerifiedOrdinaryCommit()
    {
        SaveCheckpoint(root,id,Live);
        // Model the on-disk state after a reservation but before the archive is published.
        var other = Directory.CreateDirectory(Path.Combine(root,"seed")).FullName;
        SaveCheckpoint(other,id,Live);
        SaveRecovered(other,id,Full);
        Directory.CreateDirectory(Formal);
        var name=$"{id:N}.recovered";
        File.Copy(Path.Combine(other,"practice-journal-v1",name),Path.Combine(Formal,name));
        Assert.Equal(1,Save(root,Live));
        Assert.Equal(2,SaveRecovered(root,id,Full));
        Assert.Null(Open(root,1)!.LivePlays);
        Assert.Equal(1,Open(root,2)!.LivePlays);
        Assert.Equal(2,History(root).Count);
    }
}
