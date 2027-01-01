using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Practice;
using MahjongCodex.WebStream;
using System.Collections.Immutable;

if(args.Length is <1 or >2 || !Path.IsPathFullyQualified(args[0])) return 2;
string engine=args[0];
if(args.Length==2) await LocalCheck.Run(args[1],engine);
var clock=new MonotonicClock(TimeProvider.System);
var mock=new Mock();

var first=new {n=1,name="NewRound",self=0,chang=0,ju=0,ben=0,liqibang=0,doras=new[]{"1p"},
    scores=new[]{25000,25000,25000,25000},
    tiles=new[]{"2m","4m","8m","3p","6p","8p","2s","4s","7s","1z","4z","5z","7z","5m"}};
void Need(bool ok,string msg) {if(!ok)throw new Exception(msg);}
foreach(string format in new[]{"east_only","hanchan"})
{
    using var joint=new JointAnalysis(mock,clock);
    var feed=new TestInput();
    await using var session=new Session(feed,engine,format,clock);
    feed.Push(first);
    var at=clock.Now;
    for(int i=0;i<200 && joint.Result==null;i++)
    {
        await session.Poll(default);
        joint.Tick(session);
        await Task.Delay(10);
    }
    Console.WriteLine($"{format}: rows={session.Rows} cpu={session.Responses} {session.ModelStatus} {joint.Status} {(clock.Now-at).TotalMilliseconds:F0} ms");
    Need(session.Flow.CurrentReference?.Source==ReferenceSource.LocalWorker && joint.Result?.Source==AdviceSource.Cloud &&
        session.Flow.Snapshot?.State?.MatchFormat==format && session.Flow.Snapshot.State.Hand.Length==14,"joint");
    MahjongCodex.Desktop.Presentation.DisplaySnapshot shown=new();
    using var live=new LivePanel(x=>shown=x,clock);
    live.Update(session,null,false);
    Need(shown.Turn?.Primary?.Source==AdviceSource.Akagi && shown.Turn.Codex==null,"local only");
    for(int i=0;i<100;i++)
    {
        live.Update(session,joint,false);
        if(shown.Turn?.Candidates!=null) break;
        await Task.Delay(10);
    }
    Need(shown.Turn is {Primary.Source:AdviceSource.Cloud,Akagi.Source:AdviceSource.Akagi} &&
        shown.Turn.Candidates?.Any(c=>c.Shanten!=null && c.UnseenUpper!=null &&
            c.Risks is {Length:3} risks && risks.All(r=>r.Text is not (null or "未知")))==true,"live matrix");
    Need(shown.At(shown.Turn!.Deadline).Turn==null,"deadline");
    Console.WriteLine("PASS local, joint, shanten, improvements, seat risks, expiry");
    feed.Push(new {n=2,name="DiscardTile",seat=0,tile="5m",moqie=true});
    await session.Poll(default);
    joint.Tick(session);
    live.Update(session,joint,false);
    Need(session.Flow.CurrentReference==null && joint.Result==null && shown.Turn?.Primary==null,"stale");
    feed.Push(new {n=3,name="DealTile",seat=1,tile="9m"});
    await session.Poll(default);
    Need(session.Flow.Snapshot!.Prefix[^1].Draw==null,"hidden draw");
    feed.Push(new {n=4,name="Hule",hules=new[]{new{seat=1,zimo=true}}});
    feed.Push(new {n=5,name="GameEnd"});
    await session.Poll(default);
    Need(session.Finished && session.Slot==null,"end");

}
var calls=new TestInput();
await using(var s=new Session(calls,engine,"east_only",clock))
{
    var spy=new Mock();
    using var joint=new JointAnalysis(spy,clock);
    async Task Decide(int count)
    {
        for(int i=0;i<200;i++)
        {
            await s.Poll(default);
            joint.Tick(s);
            if (joint.Result!=null && spy.Count==count) return;
            await Task.Delay(10);
        }
        throw new Exception($"decision {count} {s.ModelStatus} {joint.Status}");
    }
    calls.Push(first with {ju=3,doras=new[]{"9p"},tiles=new[]{"2m","3m","0m","6m","8m","3p","6p","2s","6s","8s","3z","1z","5z"}});
    calls.Push(new {n=2,name="DiscardTile",seat=3,tile="4m",moqie=true});
    await Decide(1);
    calls.Push(new {n=3,name="ChiPengGang",seat=0,type=0,tiles=new[]{"3m","4m","0m"},froms=new[]{0,3,0}});
    await Decide(2);
    Need(s.Flow.Suggestion?.Kind=="discard" && s.Flow.Snapshot!.State!.Melds[0].Length==1,"after chi");
    calls.Push(new {n=4,name="DiscardTile",seat=0,tile="3z",moqie=false});
    calls.Push(new {n=5,name="DealTile",seat=1});
    calls.Push(new {n=6,name="DiscardTile",seat=1,tile="7z",is_liqi=true,moqie=false});
    calls.Push(new {n=7,name="DealTile",seat=2});
    await s.Poll(default);
    Need(s.Flow.Snapshot!.State!.Riichi!.Value[1]==true && s.Flow.Snapshot.State.Sticks==1,"reach");
    Console.WriteLine("PASS red five chi -> second CPU decision, riichi acceptance");
}
var kan=new TestInput();
await using(var s=new Session(kan,engine,"east_only",clock))
{
    kan.Push(first with {doras=new[]{"9p"},tiles=new[]{"5m","5m","5m","1m","2m","8m","3p","6p","2s","6s","8s","3z","1z","0m"}});
    kan.Push(new {n=2,name="AnGangAddGang",seat=0,type=3,tiles="5m"});
    kan.Push(new {n=3,name="DealTile",seat=0,tile="9m",doras=new[]{"9p","8p"}});
    for(int i=0;i<170 && s.Flow.Suggestion==null;i++){ await s.Poll(default); await Task.Delay(10); }
    Need(s.Flow.Snapshot!.State!.DoraIndicators.Length==2 && s.Flow.Suggestion!=null,"kan");
    Console.WriteLine("PASS closed kan + indicator + replacement draw + CPU");
}
foreach(var bad in new object[]{first with {n=2},first with {scores=new[]{35000,35000,35000}},first with {self=1}})
{
    try { new MajsoulActions().Convert(JsonSerializer.SerializeToElement(bad),clock.Now); throw new Exception("accepted bad"); }
    catch(Exception ex) when(ex is InvalidDataException or FormatException) { }
}
Console.WriteLine("PASS gap, sanma, inconsistent seat rejected");
await BrowserTest.Run(engine,JsonSerializer.Serialize(first));
return 0;

sealed class TestInput:IWebTail
{
    readonly Queue<JsonElement> queue=new();
    readonly MajsoulActions bridge=new();
    public void Push(object action)=>queue.Enqueue(JsonSerializer.SerializeToElement(action));
    public ValueTask<ImmutableArray<WebRow>> PollAsync(TimeSpan now,CancellationToken token)
    {
        var result=ImmutableArray.CreateBuilder<WebRow>();
        while(queue.TryDequeue(out var row))result.AddRange(bridge.Convert(row,now));
        return ValueTask.FromResult(result.ToImmutable());
    }
    public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
}

sealed class Mock:ICodexClient
{
    public int Count;
    public ValueTask<Answer> AskAsync(Request request,CancellationToken token)
    {
        if(request.DecisionId!=request.Akagi.DecisionId || request.Facts.Count<1)throw new Exception("missing");
        Count++;
        var id=request.Akagi.ActionId;
        return ValueTask.FromResult(Answer.FromJson(JsonSerializer.Serialize(new {
            decision_id=request.DecisionId,action_id=id,fact_ids=Array.Empty<string>(),reason="合成校验"
        })));
    }
}
