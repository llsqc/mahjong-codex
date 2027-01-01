using System.Net.WebSockets;
using System.Reflection;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Practice;

static class BrowserTest
{
    public static async Task Run(string engine,string first)
    {
        var type=typeof(Session).Assembly.GetType("MahjongCodex.Practice.PracticeBrowser")!;
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(18));
        var token=stop.Token;
        async Task<IWebTail> Open()
        {
            var task=(Task)type.GetMethod("Open")!.Invoke(null,[token])!;
            await task;
            return (IWebTail)task.GetType().GetProperty("Result")!.GetValue(task)!;
        }
        var uri=new Uri("ws://127.0.0.1:42871/mahjong/");
        async Task<ClientWebSocket> Connect(string origin)
        {
            var socket=new ClientWebSocket();
            socket.Options.Proxy=null;
            socket.Options.SetRequestHeader("Origin",origin);
            try { await socket.ConnectAsync(uri,token); return socket; }
            catch { socket.Dispose(); throw; }
        }
        var pending=Open();
        try { using var denied=await Connect("https://example.invalid"); throw new Exception("origin"); }
        catch(WebSocketException) {}
        const string id="chrome-extension://clamifignpfhikndlbjnjgjajobgagfc";
        using var client=await Connect(id);
        var clock=new MonotonicClock(TimeProvider.System);
        var fake=new Mock();
        using var joint=new JointAnalysis(fake,clock);
        await using(var s=new Session(await pending,engine,"hanchan",clock))
        {
            async Task Feed(params object[] items)
            {
                var frame=JsonSerializer.SerializeToUtf8Bytes(new {at=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),items});
                await client.SendAsync(frame,WebSocketMessageType.Text,true,token);
                await s.Poll(token);
                joint.Tick(s);
            }
            await Feed(JsonElement.Parse(first));
            for(int i=0;i<150 && joint.Result==null;i++){await Task.Delay(15,token);await Feed();}
            if(fake.Count!=1 || joint.Result==null)throw new Exception("reader "+joint.Status);
            await Feed(new {n=2,name="DiscardTile",seat=0,tile="5m",moqie=true});
            if(joint.Result!=null || s.Flow.Suggestion!=null)throw new Exception("stale");
        }
        pending=Open();
        using var next=await Connect(id);
        await using var second=await pending;
        await next.SendAsync("{\"error\":true}"u8.ToArray(),WebSocketMessageType.Text,true,token);
        try { await second.PollAsync(clock.Now,token); throw new Exception("reader fault"); }
        catch(IOException e) when(e.Message=="read_unavailable") {}
        Console.WriteLine("PASS origin, loopback -> CPU -> mock Codex -> revoke, disconnect, reconnect and fault");
    }
}
