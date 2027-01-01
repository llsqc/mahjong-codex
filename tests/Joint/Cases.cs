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

    public static async Task Run(string root,string[] rows)
    {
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
