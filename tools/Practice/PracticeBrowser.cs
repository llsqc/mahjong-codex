using System.Collections.Immutable;
using System.Diagnostics;
using System.Net;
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
    const string Address="http://127.0.0.1:42871/mahjong/";
    const string Extension="chrome-extension://clamifignpfhikndlbjnjgjajobgagfc";
    readonly MajsoulActions parser=new();
    readonly WebSocket socket;
    readonly byte[] buffer=new byte[32768];
    readonly HttpListener server;
    internal bool Waiting { get; private set; }=true;
    PracticeBrowser(WebSocket socket,HttpListener server) { this.socket=socket; this.server=server; }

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

    // The only browser action is an explicit, independent request to open the game.
    public static void Launch()
    {
        string exe=new[]{
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Google","Chrome","Application","chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Google","Chrome","Application","chrome.exe")
        }.FirstOrDefault(File.Exists) ?? throw new IOException("browser_missing");
        using var handle=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,ArgumentList={Start}});
    }

    public static async Task<PracticeBrowser> Open(CancellationToken token)
    {
        var server=new HttpListener();
        try
        {
            server.Prefixes.Add(Address);
            server.Start();
            while(true)
            {
                var context=await server.GetContextAsync().WaitAsync(token);
                var request=context.Request;
                if(!request.IsWebSocketRequest || request.Headers["Origin"]!=Extension ||
                    request.RawUrl!="/mahjong/" || request.RemoteEndPoint?.Address.Equals(IPAddress.Loopback)!=true)
                {
                    context.Response.StatusCode=403;
                    context.Response.Close();
                    continue;
                }
                var connection=await context.AcceptWebSocketAsync(null).WaitAsync(token);
                return new(connection.WebSocket,server);
            }
        }
        catch { server.Close(); throw; }
    }

    public async ValueTask<ImmutableArray<WebRow>> PollAsync(TimeSpan now,CancellationToken token)
    {
        using var tick=CancellationTokenSource.CreateLinkedTokenSource(token);
        tick.CancelAfter(TimeSpan.FromSeconds(3));
        int length=0;
        while(true)
        {
            var part=await socket.ReceiveAsync(buffer.AsMemory(length),tick.Token);
            if(part.MessageType!=WebSocketMessageType.Text || (length+=part.Count)>=buffer.Length)
                throw new IOException("page_lost");
            if(part.EndOfMessage)break;
        }
        var data=JsonElement.Parse(buffer.AsSpan(0,length));
        if(data.TryGetProperty("error",out _)) throw new IOException("read_unavailable");
        long delay=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-data.GetProperty("at").GetInt64();
        if(delay is < -500 or >1000) throw new IOException("stale_page");
        Waiting=data.TryGetProperty("waiting",out var waiting) && waiting.GetBoolean();
        var items=data.GetProperty("items");
        if(Waiting && items.GetArrayLength()!=0) throw new InvalidDataException();
        if(items.GetArrayLength()>64) throw new InvalidDataException();
        var batch=ImmutableArray.CreateBuilder<WebRow>();
        foreach(var item in items.EnumerateArray()) batch.AddRange(parser.Convert(item,now));
        return batch.ToImmutable();
    }

    public ValueTask DisposeAsync()
    {
        socket.Dispose();
        server.Close();
        return ValueTask.CompletedTask;
    }
}
