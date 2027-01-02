using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Practice;
using MahjongCodex.Codex;

if (args is not ([] or ["--layout"] or ["--library-window"] or ["--library"] or ["--midpoint"] or ["--window"] or ["--warm"] or ["--one-synthetic-turn"])) return 2;
bool real=args is ["--warm"] or ["--one-synthetic-turn"];
var clock=new MonotonicClock(TimeProvider.System);
var mock=new Probe();
using var joint=real?JointAnalysis.Connect(clock):new JointAnalysis(mock,clock);
try { await joint.WarmAsync(default); }
catch(CodexFailure e) { Console.WriteLine("preflight failed "+e.Code); return 3; }
Console.WriteLine($"warm {clock.Now.TotalMilliseconds:F0} ms");
if (args is ["--warm"]) return 0;

// Fixed synthetic data only. No user-selectable input.
var root=Directory.CreateDirectory(Path.GetFullPath("scratch/joint-"+Guid.NewGuid().ToString("N"))).FullName;
var path=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"logs","fixture")).FullName,"inspector.jsonl");
File.WriteAllText(path,"");
await using var session=new Session(path,"hanchan",root,clock);
string[] rows=[
    """{"event":{"id":0,"type":"start_game"},"kind":"mjai_event","ts_ms":1060}""",
    """{"event":{"bakaze":"E","dora_marker":"1p","honba":0,"kyoku":1,"kyotaku":0,"oya":0,"scores":[25000,25000,25000,25000],"tehais":[["2m","4m","8m","3p","6p","8p","2s","4s","7s","E","N","P","C"],["?","?","?","?","?","?","?","?","?","?","?","?","?"],["?","?","?","?","?","?","?","?","?","?","?","?","?"],["?","?","?","?","?","?","?","?","?","?","?","?","?"]],"type":"start_kyoku"},"kind":"mjai_event","ts_ms":1065}""",
    """{"event":{"actor":0,"pai":"5m","type":"tsumo"},"kind":"mjai_event","ts_ms":1125}""",
    """{"action":{"actor":0,"pai":"5m","tsumogiri":true,"type":"dahai"},"actor_id":0,"kind":"bot_reaction","trigger":{"actor":0,"pai":"5m","type":"tsumo"},"ts_ms":1135}""",
    """{"event":{"actor":0,"pai":"5m","tsumogiri":true,"type":"dahai"},"kind":"mjai_event","ts_ms":1195}"""
];
if(args is ["--midpoint"] or ["--library"])
{
    try { await Midpoint.Run(root,rows,args is ["--library"]); return 0; }
    catch(Exception e) { Console.Error.WriteLine(e); return 1; }
}
if(args is ["--layout"])
{
    try { await WindowCheck.Run(root,rows,layout:true); Console.WriteLine("PASS layout "+root); return 0; }
    catch(Exception e) { Console.Error.WriteLine(e); return 1; }
}
if(args is ["--library-window"])
{
    try { await WindowCheck.Run(root,rows,true); Console.WriteLine("PASS library window "+root); return 0; }
    catch(Exception e) { Console.Error.WriteLine(e); return 1; }
}
if(args is ["--window"])
{
    await WindowCheck.Run(root,rows);
    Console.WriteLine("PASS packaged WPF "+root);
    return 0;
}
async Task Push(IEnumerable<string> input)
{
    File.AppendAllLines(path,input);
    await session.Poll(default);
    joint.Tick(session);
}
await Push(rows.Take(3));
if(joint.Requests!=0) throw new Exception("missing Akagi");
await Push([rows[3]]);
if(joint.Requests!=1) throw new Exception("not bound");
if (PracticeFrames.Live(session,joint) is not { SuggestedIndex:13,Status:"Akagi 建议" })
    throw new Exception("missing immediate Akagi suggestion");
for(int i=0;i<520 && joint.Result==null && joint.Status.Contains("分析中");i++)
{
    await Task.Delay(10);
    joint.Tick(session);
}
Console.WriteLine($"requests={joint.Requests} sent={joint.Sent} failure={joint.Failure} {joint.Status}");
if(joint.Result is not { Source:AdviceSource.Cloud } result || !real && mock.Count!=1) return 4;
Console.WriteLine($"accepted {PracticeText.Advice(result.Action)} {result.Elapsed.TotalMilliseconds:F0}ms");
var final=PracticeFrames.Live(session,joint);
if(final.Status!="Codex 建议" || final.Action!=PracticeText.Advice(result.Action) || final.SuggestedIndex<0 ||
   !real && result.Action.Id==session.Flow.Suggestion!.Id) throw new Exception("frame");
await Push([rows[4]]);
if(joint.Result!=null || joint.Requests!=1) throw new Exception("stale");
if(!real) await Cases.Run(root,rows);
return 0;

sealed class Probe : ICodexClient
{
    public int Count;
    public Task Gate { get; init; } = Task.CompletedTask;
    public async ValueTask<Answer> AskAsync(Request request,CancellationToken token)
    {
        Count++;
        await Gate.WaitAsync(token);
        if(request.Akagi.DecisionId!=request.DecisionId || request.State.Hand.Length!=14 ||
            request.Facts.Count==0 || request.State.MatchFormat!="hanchan") throw new Exception("input");
        var id=request.Actions.First(x=>x.Id!=request.Akagi.ActionId).Id;
        return Answer.FromJson(JsonSerializer.Serialize(new {
            decision_id=request.DecisionId,action_id=id,fact_ids=new[]{"ukeire."+id},reason="比较进张"
        }));
    }
}
