using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Practice;

static class BrowserTest
{
    public static async Task Run(string engine,string first)
    {
        var root=Path.GetFullPath("scratch/browser28-"+Guid.NewGuid().ToString("N"));
        var type=typeof(Session).Assembly.GetType("MahjongCodex.Practice.PracticeBrowser")!;
        var start=(ProcessStartInfo)type.GetMethod("LaunchInfo",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,[root])!;
        start.ArgumentList.RemoveAt(start.ArgumentList.Count-1);
        start.ArgumentList.Add("--headless=new");
        start.ArgumentList.Add("--host-resolver-rules=MAP * ~NOTFOUND");
        string file=root+".html";
        File.WriteAllText(file,"""
            <!doctype html><script>
                window.view={DesktopMgr:{Inst:{seat:0}}};
                for(const k of ['NewRound','DealTile','DiscardTile','ChiPengGang','AnGangAddGang','Hule','NoTile','LiuJu','GameEndResult'])
                    view['Action'+k]={play(data){return this===view['Action'+k] && !!data;}};
            </script>
            """);
        var fixture=new Uri(file).AbsoluteUri;
        start.ArgumentList.Add(fixture);
        using var child=Process.Start(start)!;
        try
        {
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(18));
            var token=stop.Token;
            var portPath=Path.Combine(root,"DevToolsActivePort");
            while(!File.Exists(portPath))await Task.Delay(100,token);
            await Task.Delay(400,token);
            var port=int.Parse(File.ReadAllLines(portPath)[0]);
            using var http=new HttpClient(new HttpClientHandler {UseProxy=false});
            var tabs=JsonElement.Parse(await http.GetByteArrayAsync($"http://127.0.0.1:{port}/json/list",token));
            var tab=tabs.EnumerateArray().Single(x=>x.GetProperty("url").GetString()==fixture && x.GetProperty("type").GetString()=="page");
            var endpoint=new Uri(tab.GetProperty("webSocketDebuggerUrl").GetString()!);
            var page=(IWebTail)Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic,null,[Process.GetProcessById(child.Id)],null)!;
            Task<JsonElement> Eval(string script)=>(Task<JsonElement>)type.GetMethod("Call",BindingFlags.NonPublic|BindingFlags.Instance)!
                .Invoke(page,["Runtime.evaluate",new {expression=script,returnByValue=true},token])!;
            var attach=(Task)type.GetMethod("Attach",BindingFlags.NonPublic|BindingFlags.Instance)!
                .Invoke(page,[endpoint,token,fixture])!;
            await attach;
            var clock=new MonotonicClock(TimeProvider.System);
            var fake=new Mock();
            using var joint=new JointAnalysis(fake,clock);
            await using var s=new Session(page,engine,"hanchan",clock);
            if(!(await Eval("view.ActionNewRound.play("+first+")")).GetProperty("value").GetBoolean())throw new Exception("callback");
            for(int i=0;i<150 && joint.Result==null;i++)
            {
                await s.Poll(token);
                joint.Tick(s);
                await Task.Delay(12,token);
            }
            if(fake.Count!=1 || joint.Result==null)throw new Exception("browser "+joint.Status);
            await Eval("view.ActionDiscardTile.play({seat:0,tile:'5m',moqie:true})");
            await s.Poll(token);
            joint.Tick(s);
            if(joint.Result!=null || s.Flow.Suggestion!=null)throw new Exception("stale");
            Console.WriteLine("PASS Chromium offline fixture -> visible action -> real CPU -> mock Codex -> clear");
        }
        finally { if(!child.HasExited) child.Kill(true); }
    }
}
