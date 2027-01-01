using System.Collections.Immutable;
using System.Diagnostics;
using System.Net.Http;
using System.Net.WebSockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.WebStream;

namespace MahjongCodex.Practice;

internal sealed class PracticeBrowser : IWebTail
{
    const string Start="https://game.maj-soul.com/1/";
    readonly ClientWebSocket socket=new();
    readonly byte[] receive=new byte[65536];
    readonly MajsoulActions parser=new();
    readonly Process browser;
    string? observer;
    int next;
    PracticeBrowser(Process process) { browser=process; socket.Options.Proxy=null; }

    internal static bool Enabled => Pin?.Length==64;
    static string? Pin => typeof(PracticeBrowser).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .SingleOrDefault(x=>x.Key=="AkagiCoreHash")?.Value;

    static string EngineFolder(string home)
    {
#if UNIFIED
        return Path.Combine(home,"engine");
#else
        return Path.GetFullPath(Path.Combine(home,"..","AkagiCore28"));
#endif
    }

    public static string Worker(string home)
    {
        string? pin=Pin;
        string path=Path.GetFullPath(Path.Combine(EngineFolder(home),"akagi-worker.exe"));
        if(pin?.Length!=64 || !File.Exists(path)) throw new IOException("core_missing");
        using var input=File.OpenRead(path);
        if(!Convert.ToHexString(SHA256.HashData(input)).Equals(pin,StringComparison.OrdinalIgnoreCase))
            throw new IOException("core_missing");
        return path;
    }

    internal static ProcessStartInfo LaunchInfo(string profile)
    {
        string exe=new[]{
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Google","Chrome","Application","chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Google","Chrome","Application","chrome.exe")
        }.FirstOrDefault(File.Exists) ?? throw new IOException("browser_missing");
        return new(exe) { UseShellExecute=false, ArgumentList={
            "--user-data-dir="+profile,"--no-first-run","--no-default-browser-check","--disable-extensions",
            "--disable-sync","--disable-background-networking","--remote-debugging-port=0","--disable-background-mode","--new-window",Start
        }};
    }

    public static async Task<PracticeBrowser> Open(CancellationToken token)
    {
        // Keep site storage across package upgrades, separate from personal Chrome and portable files.
        string profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MahjongCodex","PracticeChrome");
        if(Directory.Exists(profile) && (File.GetAttributes(profile)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("profile");
        Directory.CreateDirectory(profile);
        string portPath=Path.Combine(profile,"DevToolsActivePort");
        var old=File.GetLastWriteTimeUtc(portPath);
        var process=Process.Start(LaunchInfo(profile)) ?? throw new IOException("launch");
        var page=new PracticeBrowser(process);
        try
        {
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromMinutes(3));
            using var http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false,UseCookies=false})
                {MaxResponseContentBufferSize=256*1024};
            while(true)
            {
                await Task.Delay(250,limit.Token);
                if(process.HasExited) throw new IOException("browser_closed");
                if(File.GetLastWriteTimeUtc(portPath)==old) continue;
                var lines=await File.ReadAllLinesAsync(portPath,limit.Token);
                if(lines.Length<2 || !ushort.TryParse(lines[0],out var port) || port<1024) continue;
                var pages=JsonElement.Parse(await http.GetByteArrayAsync($"http://127.0.0.1:{port}/json/list",limit.Token));
                var matches=pages.EnumerateArray().Where(x=>x.GetProperty("type").GetString()=="page" &&
                    x.GetProperty("url").GetString()?.StartsWith(Start,StringComparison.Ordinal)==true).ToArray();
                if(matches.Length==0) continue;
                if(matches.Length!=1) throw new IOException("ambiguous_page");
                var endpoint=new Uri(matches[0].GetProperty("webSocketDebuggerUrl").GetString()!);
                if(endpoint.Scheme!="ws" || endpoint.Host!="127.0.0.1" || endpoint.Port!=port ||
                    !endpoint.AbsolutePath.StartsWith("/devtools/page/",StringComparison.Ordinal))
                    throw new IOException("page");
                await page.Attach(endpoint,limit.Token);
                return page;
            }
        }
        catch { await page.DisposeAsync(); throw; }
    }

    async Task Attach(Uri endpoint,CancellationToken token,string allowed=Start)
    {
        await socket.ConnectAsync(endpoint,token);
        using var reader=new StreamReader(typeof(PracticeBrowser).Assembly.GetManifestResourceStream("VisibleActions.js")!);
        string script=await reader.ReadToEndAsync(token);
        while(observer==null)
        {
            var remote=await Call("Runtime.evaluate",new {
                expression="location.href.startsWith("+JsonSerializer.Serialize(allowed)+") ? "+script.Trim()+" : null", silent=true
            },token);
            if(remote.TryGetProperty("objectId",out var obj)) observer=obj.GetString();
            else await Task.Delay(400,token);
        }
    }

    async Task<JsonElement> Call(string method,object parameters,CancellationToken token)
    {
        int id=++next;
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {id,method,@params=parameters});
        await socket.SendAsync(bytes.AsMemory(),WebSocketMessageType.Text,true,token);
        var buffer=receive;
        while(true)
        {
            int count=0;
            while(true)
            {
                var part=await socket.ReceiveAsync(buffer.AsMemory(count),token);
                if(part.MessageType!=WebSocketMessageType.Text || (count+=part.Count)>=buffer.Length)
                    throw new IOException("page_lost");
                if(part.EndOfMessage)break;
            }
            var msg=JsonElement.Parse(buffer.AsSpan(0,count));
            if(!msg.TryGetProperty("id",out var response)) continue;
            if(response.GetInt32()!=id || !msg.TryGetProperty("result",out var body) ||
               body.TryGetProperty("exceptionDetails",out _)) throw new IOException("page_lost");
            return method=="Page.close" ? body : body.GetProperty("result");
        }
    }

    public async ValueTask<ImmutableArray<WebRow>> PollAsync(TimeSpan now,CancellationToken token)
    {
        using var tick=CancellationTokenSource.CreateLinkedTokenSource(token);
        tick.CancelAfter(TimeSpan.FromSeconds(2));
        var data=(await Call("Runtime.callFunctionOn",new {objectId=observer,returnByValue=true,
            functionDeclaration="function(){return this.read()}"} ,tick.Token)).GetProperty("value");
        var batch=ImmutableArray.CreateBuilder<WebRow>();
        foreach(var item in data.GetProperty("items").EnumerateArray())
        {
            double age=data.GetProperty("now").GetDouble()-item.GetProperty("at").GetDouble();
            if(age is <0 or >1000) throw new IOException("stale_page");
            batch.AddRange(parser.Convert(item,now));
        }
        return batch.ToImmutable();
    }

    public async ValueTask DisposeAsync()
    {
        using var stop=new CancellationTokenSource(750);
        try
        {
            if(socket.State==WebSocketState.Open)
            {
                if(observer!=null) await Call("Runtime.callFunctionOn",new {objectId=observer,functionDeclaration="function(){this.stop()}"},stop.Token);
                // A normal window can contain other tabs. Close only the attached game page.
                await Call("Page.close",new {},stop.Token);
            }
        }
        catch(Exception e) when(e is IOException or WebSocketException or OperationCanceledException or InvalidOperationException) { }
        finally
        {
            socket.Dispose();
            if(observer!=null && !browser.HasExited)
            {
                try
                {
                    using var timeout=new CancellationTokenSource(3000);
                    try { await browser.WaitForExitAsync(timeout.Token); }
                    catch(OperationCanceledException) { /* Never force-close Chrome or interrupt profile writes. */ }
                }
                catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
            browser.Dispose();
        }
    }
}
