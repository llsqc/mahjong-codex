using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Practice;

static class Cases
{
    sealed class Controlled(string mode) : ICodexClient
    {
        public int Count;
        public TaskCompletionSource Ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async ValueTask<Answer> AskAsync(Request request,CancellationToken token)
        {
            Count++;
            Ready.TrySetResult();
            if (mode=="cancel") await Resume.Task;
            if (mode=="fail") throw new IOException();
            var id=mode=="illegal" ? "outside" : request.Akagi.ActionId;
            return Answer.FromJson(JsonSerializer.Serialize(new {
                decision_id=request.DecisionId,action_id=id,fact_ids=Array.Empty<string>(),reason="参考"
            }));
        }
    }

    sealed class TestClock : IClock
    {
        public TimeSpan Now { get; set; }=TimeSpan.FromSeconds(1);
    }

    // Hold the first answer even when the host cancels it. A later request must not
    // queue behind this adapter or resurrect its stale response.
    sealed class BarrierClient : ICodexClient
    {
        public int Count;
        public CancellationToken FirstToken;
        public TaskCompletionSource<string> Started=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async ValueTask<Answer> AskAsync(Request request,CancellationToken token)
        {
            if(Interlocked.Increment(ref Count)==1)
            {
                FirstToken=token;
                Started.SetResult(request.DecisionId);
                await Release.Task;
            }
            return Answer.FromJson(JsonSerializer.Serialize(new {
                decision_id=request.DecisionId,action_id=request.Akagi.ActionId,
                fact_ids=Array.Empty<string>(),reason="对照"
            }));
        }
    }

    static async Task Overlap(string root,string[] rows,string mode)
    {
        var clock=new TestClock();
        var a=new BarrierClient();
        var b=new BarrierClient();
        using var joint=new JointAnalysis(a,b,clock);
        var path=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"logs",mode)).FullName,"inspector.jsonl");
        File.WriteAllText(path,"");
        await using var s=new Session(path,"hanchan",root,clock);
        async Task Push(params string[] input)
        {
            File.AppendAllLines(path,input);
            await s.Poll(default);
            joint.Tick(s);
        }
        async Task Until(Func<bool> condition)
        {
            for(int i=0;i<300 && !condition();i++)
            {
                await Task.Delay(10);
                joint.Tick(s);
            }
            if(!condition())throw new Exception(mode+" "+joint.Status);
        }
        int ts=1300;
        string Event(string kind,int actor,string tile)=>JsonSerializer.Serialize(new {
            kind="mjai_event",ts_ms=ts+=50,@event=new {type=kind,actor,pai=tile,tsumogiri=kind=="dahai"}
        });
        async Task Draw(string tile,string other)
        {
            await Push(Event("tsumo",1,"?"),Event("dahai",1,other),Event("tsumo",2,"?"),Event("dahai",2,other),
                Event("tsumo",3,"?"),Event("dahai",3,other),Event("tsumo",0,tile),
                rows[3].Replace("5m",tile).Replace("1135",(ts+=50).ToString()));
        }
        await Push(rows[..4]);
        var first=await a.Started.Task.WaitAsync(TimeSpan.FromSeconds(4));
        clock.Now+=TimeSpan.FromSeconds(6);
        joint.Tick(s);
        if(!joint.Thinking || a.FirstToken.IsCancellationRequested) throw new Exception("fixed timeout");
        if(mode=="expired")
        {
            a.Release.SetResult();
            await Until(()=>joint.CurrentAnswer?.Key.DecisionId==first);
            if(joint.Result!=null) throw new Exception("late returned live");
        }
        await Push(rows[4]);
        if(joint.Result!=null || joint.CurrentAnswer!=null ||
            (mode=="expired" ? joint.PreviousResult?.Key.DecisionId!=first : !joint.PreviousThinking))
            throw new Exception("first discard "+joint.Status);
        await Draw("4p","9s");
        var second=await b.Started.Task.WaitAsync(TimeSpan.FromSeconds(4));
        if(first==second || joint.Requests!=2 || !joint.Thinking) throw new Exception("not parallel");
        b.Release.SetResult();
        await Until(()=>joint.Result?.Key.DecisionId==second);
        clock.Now=s.Flow.Snapshot!.Deadline-TimeSpan.FromMilliseconds(250);
        joint.Tick(s);
        if(joint.Result?.Key.DecisionId!=second) throw new Exception("revoked before live deadline");
        if(mode=="reverse")
        {
            a.Release.SetResult();
            await Until(()=>joint.PreviousResult?.Key.DecisionId==first);
            if(joint.Result?.Key.DecisionId!=second) throw new Exception("reordered");
        }
        await Push(Event("dahai",0,"4p"));
        if(joint.PreviousResult?.Key.DecisionId!=second || joint.Result!=null || joint.PreviousThinking)
            throw new Exception("second discard");
        if(mode=="retire")
        {
            await Until(()=>a.FirstToken.IsCancellationRequested);
            await Draw("3p","9m");
            await Until(()=>joint.Result!=null);
            var third=joint.Result;
            a.Release.SetResult();
            await Task.Delay(80);
            joint.Tick(s);
            if(joint.Result!=third || joint.PreviousResult?.Key.DecisionId!=second ||
                a.Count!=2 || b.Count!=1 || joint.Requests!=3) throw new Exception("stale leaked or retry");
        }
        Console.WriteLine("PASS "+mode);
    }

    public static async Task Run(string root,string[] rows)
    {
        foreach(string mode in new[]{"expired","reverse","retire"}) await Overlap(root,rows,mode);
        foreach (string mode in new[]{"fail","illegal","cancel","chi"})
        {
            var clock=new MonotonicClock(TimeProvider.System);
            var client=new Controlled(mode);
            using var joint=new JointAnalysis(client,clock);
            var path=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"logs",mode)).FullName,"inspector.jsonl");
            File.WriteAllText(path,"");
            await using var s=new Session(path,"east_only",root,clock);
            async Task Push(IEnumerable<string> input)
            {
                File.AppendAllLines(path,input);
                await s.Poll(default);
                joint.Tick(s);
            }
            async Task Wait()
            {
                for(int i=0;i<500 && joint.Thinking;i++)
                {
                    await Task.Delay(10);
                    joint.Tick(s);
                }
                if(joint.Thinking) throw new Exception("wait");
            }
            if(mode=="chi")
            {
                string[] fixture=File.ReadAllLines("scratch/qa24final/east_only/chi.jsonl");
                await Push(fixture.Take(5));
                await Wait();
                if(joint.Result?.Action.Kind!="chi") throw new Exception("chi "+joint.Status);
                await Push(fixture.Skip(5).Take(2));
                await Wait();
                if(joint.Result?.Action.Kind!="discard" || client.Count!=2) throw new Exception("after call "+joint.Status);
            }
            else
            {
                await Push(rows.Take(4));
                await client.Ready.Task.WaitAsync(TimeSpan.FromSeconds(4));
                if(mode=="cancel")
                {
                    await Push([rows[4]]);
                    client.Resume.SetResult();
                    await Task.Delay(80);
                    joint.Tick(s);
                    if(PracticeFrames.Live(s,joint).SuggestedIndex!=-1) throw new Exception("late");
                }
                else
                {
                    await Wait();
                    if(PracticeFrames.Live(s,joint) is not {Status:"Akagi 兜底",SuggestedIndex:13}) throw new Exception("fallback");
                }
                if(joint.Result!=null || client.Count!=1) throw new Exception(mode);
            }
            Console.WriteLine("PASS "+mode);
        }
    }
}
