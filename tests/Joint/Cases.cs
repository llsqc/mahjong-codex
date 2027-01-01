using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Codex;
using MahjongCodex.Practice;

static class Cases
{
    sealed class WarmPeer(bool reject) : ISimulatedTransport
    {
        public readonly TaskCompletionSource Started=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        string? response;

        public Task WriteAsync(string line,CancellationToken token)
        {
            var message=JsonElement.Parse(line);
            if(!message.TryGetProperty("id",out var number)) return Task.CompletedTask;
            object result=message.GetProperty("method").GetString() switch
            {
                "initialize"=>new {},
                "config/read"=>new {config=new {}},
                "account/read"=>new {account=new {type="chatgpt",planType="pro"}},
                "account/rateLimits/read"=>new {rateLimits=new {primary=new {usedPercent=0}}},
                "model/list"=>new {data=new[]{new {model="gpt-6-luna",hidden=reject}}},
                _=>throw new Exception("unexpected call")
            };
            response=JsonSerializer.Serialize(new {id=number.GetInt32(),result});
            return Task.CompletedTask;
        }

        public async Task<string?> ReadAsync(CancellationToken token)
        {
            Started.TrySetResult();
            await Release.Task.WaitAsync(token);
            return response;
        }
        public void Dispose() {}
    }

    static async Task Warm(bool reject)
    {
        var clock=new MonotonicClock(TimeProvider.System);
        var a=new WarmPeer(false);
        var b=new WarmPeer(reject);
        using var first=new DecisionClient(()=>a,clock,TimeProvider.System,MahjongCodex.Decision.Scheduler.DeadlineFor,true);
        using var second=new DecisionClient(()=>b,clock,TimeProvider.System,MahjongCodex.Decision.Scheduler.DeadlineFor,true);
        using var joint=new JointAnalysis(first,second,clock);
        var warm=joint.WarmAsync(default);
        await Task.WhenAll(a.Started.Task,b.Started.Task).WaitAsync(TimeSpan.FromSeconds(4));
        a.Release.SetResult();
        await Task.Delay(80);
        if(warm.IsCompleted || joint.Status.Contains("已就绪")) throw new Exception("premature warmup");
        b.Release.SetResult();
        try
        {
            await warm.WaitAsync(TimeSpan.FromSeconds(4));
            if(reject || !joint.Status.Contains("已就绪")) throw new Exception("missing warmup rejection");
            await Task.WhenAll(first.WarmupAsync(clock.Now+TimeSpan.FromSeconds(4)).AsTask(),
                second.WarmupAsync(clock.Now+TimeSpan.FromSeconds(4)).AsTask());
        }
        catch(CodexFailure e) when(reject && e.Code=="model_unavailable" && !joint.Status.Contains("已就绪")) {}
        Console.WriteLine("PASS warm "+(reject?"rejected":"ready"));
    }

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
            if (mode=="fail") throw new IOException("PRIVATE");
            if (mode is "redact" or "quota") throw new MahjongCodex.Codex.CodexFailure(
                AdapterFailure.Unavailable, mode=="redact" ? "PRIVATE" : "usageLimitExceeded");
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
        await Push(rows[..3]);
        bool actionBound=s.Flow.Snapshot!.Deadline==TimeSpan.MaxValue;
        if(actionBound) clock.Now+=TimeSpan.FromSeconds(7);
        await Push(rows[3]);
        var first=await a.Started.Task.WaitAsync(TimeSpan.FromSeconds(4));
        clock.Now+=TimeSpan.FromSeconds(6);
        joint.Tick(s);
        if(!joint.Thinking || a.FirstToken.IsCancellationRequested) throw new Exception("fixed timeout");
        if(mode=="expired")
        {
            a.Release.SetResult();
            await Until(()=>joint.CurrentAnswer?.Key.DecisionId==first);
            if(actionBound != (joint.Result!=null))
                throw new Exception("inconsistent operation lifetime");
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
        clock.Now=s.Flow.Snapshot!.Deadline==TimeSpan.MaxValue ? clock.Now+TimeSpan.FromSeconds(8) :
            s.Flow.Snapshot.Deadline-TimeSpan.FromMilliseconds(250);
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
        Console.WriteLine("PASS "+mode+(actionBound ? " (7s reference, 6s answer, action bound)" : " (legacy deadline)"));
    }

    public static async Task Run(string root,string[] rows)
    {
        await Warm(false);
        await Warm(true);
        foreach(string mode in new[]{"expired","reverse","retire"}) await Overlap(root,rows,mode);
        foreach (string mode in new[]{"fail","illegal","cancel","chi","redact","quota"})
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
                    string expected=mode switch { "redact"=>"adapter_failure", "quota"=>"usageLimitExceeded",
                        "illegal"=>"invalid", _=>"transport_error" };
                    if(joint.Failure!=expected || joint.Paused!=(mode=="quota") ||
                        !joint.Status.Contains(expected) || joint.Status.Contains("PRIVATE"))
                        throw new Exception("diagnostic "+mode+" "+joint.Failure);
                    if(PracticeFrames.Live(s,joint) is not {Status:"Akagi 兜底",SuggestedIndex:13}) throw new Exception("fallback");
                    if(mode!="quota")
                    {
                        await Push([rows[4]]);
                        if(joint.PreviousFailure!=expected) throw new Exception("lost previous failure");
                    }
                }
                if(joint.Result!=null || client.Count!=1) throw new Exception(mode);
            }
            Console.WriteLine("PASS "+mode);
        }
    }
}
