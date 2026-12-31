using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using MahjongCodex.Codex.Transport;
using System.Text.Json;
using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Sessions;
using MahjongCodex.Codex;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using Xunit;
using Xunit.Abstractions;

namespace MahjongCodex.App.Tests.Task227;

public sealed class AssemblyTests(ITestOutputHelper output) : ISessionDisplay
{
    private static readonly string Scratch = Path.GetFullPath("../../../../../../scratch", AppContext.BaseDirectory);
    private static readonly BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
    private static object Create(string name) =>
        Activator.CreateInstance(typeof(App).Assembly.GetType("MahjongCodex.App." + name, true)!, true)!;

    [Fact]
    public async Task FrozenLibrary()
    {
        var startup = Stopwatch.StartNew();
        var matches = await DemoLibrary.LoadAsync(Path.Combine(Scratch, "demo-v1"), default);
        Assert.Equal(20, matches.Length);
        Assert.Equal(140, matches.Sum(m => m.Hands.Length));
        using var demo = new DemoController(matches, new MonotonicClock(TimeProvider.System));
        output.WriteLine($"library to first snapshot = {startup.Elapsed.TotalMilliseconds:F2} ms");
        demo.SelectMatch(1);
        demo.SelectHand(1);
        demo.Seek(0);
        var play = demo.Commands.DemoCommand!;
        play.Execute("play");
        demo.Tick();
        Assert.Equal(2, demo.Current.Demo!.TurnNumber);
        play.Execute("play");
        demo.Tick();
        Assert.Equal(2, demo.Current.Demo.TurnNumber);
        int count = 0;
        for (int i = 0; i < matches.Length; i++)
        {
            demo.SelectMatch(i);
            foreach (var turn in matches[i].Hands.SelectMany(h => h.Turns))
            {
                demo.Commands.SelectHistory!.Execute(turn.Entry.Key);
                var s = demo.Current;
                Assert.False(s.Live || s.Connected || s.Ready);
                Assert.Null(s.Session);
                Assert.Equal(turn.Entry.Key, s.SelectedHistory);
                Assert.True(s.Turn!.Legal.Complete);
                foreach (var advice in new[] { s.Turn.Primary!, s.Turn.Akagi! })
                {
                    Assert.Equal(AdviceSource.Offline, advice.Source);
                    Assert.Equal(s.Turn.Key, advice.Key);
                    Assert.True(s.Turn.Allows(advice.Action));
                }
                Assert.Contains(turn.Notes, n => n.Seq == turn.Seq && n.Codex == s.Demo!.CodexText);
                Assert.All(s.Turn.Candidates!.Value, c =>
                {
                    Assert.NotNull(c.Shanten);
                    Assert.Equal(c.UnseenUpper, c.Improvements!.Value.Sum(x => x.Unseen));
                    Assert.Equal(3, c.Risks!.Value.Select(r => r.Seat).Distinct().Count());
                });
                count++;
            }
        }
        Assert.Equal(1498, count);
    }

    [Fact]
    public async Task RejectExtraCandidateAndStaleSelection()
    {
        var source = (ISyntheticDiscovery)Create("BuiltInLog");
        await using var owned = (IAsyncDisposable)source;
        var root = (string)source.GetType().GetProperty("Root", Internal)!.GetValue(source)!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => source.DiscoverAsync(Scratch, default));
        var old = Assert.Single(await source.DiscoverAsync(root, default));
        var sibling = Directory.CreateDirectory(Path.Combine(root, "second"));
        var file = Path.Combine(sibling.FullName, "inspector.jsonl");
        File.WriteAllText(file, "synthetic sentinel");
        try
        {
            Assert.Empty(await source.DiscoverAsync(root, default));
            await Assert.ThrowsAsync<ArgumentException>(() => source.BindAsync(old.Id, default));
            Assert.Equal("synthetic sentinel", File.ReadAllText(file));
        }
        finally { File.Delete(file); sibling.Delete(); }
        Assert.NotEqual(old.Id, Assert.Single(await source.DiscoverAsync(root, default)).Id);
    }

    private sealed class Probe : ISimulatedTransport
    {
        private readonly ISimulatedTransport peer = (ISimulatedTransport)Create("SimulatedPeer");
        internal readonly ConcurrentQueue<JsonElement> Requests = new();
        internal bool Closed;
        internal volatile bool Ready;
        public void Dispose() { peer.Dispose(); Closed = true; }
        public Task<string?> ReadAsync(CancellationToken token) => peer.ReadAsync(token);
        public Task WriteAsync(string line, CancellationToken token)
        {
            var rpc = JsonElement.Parse(line);
            if (rpc.GetProperty("method").GetString() == "turn/start")
                Requests.Enqueue(JsonElement.Parse(rpc.GetProperty("params").GetProperty("input")[0].GetProperty("text").GetString()!));
            var result = peer.WriteAsync(line, token);
            if (rpc.GetProperty("method").GetString() == "model/list") Ready = true;
            return result;
        }
    }

    private volatile DisplaySnapshot current = new();
    private readonly ConcurrentQueue<DecisionKey> revoked = new();
    void IDisplaySink.Present(DisplaySnapshot frame) => current = frame;
    void ISessionDisplay.Revoke(TableSession session, DecisionKey? key, RevocationReason reason)
    {
        if (key != null) revoked.Enqueue(key);
    }

    [Fact]
    public async Task WarmChildToDisplayAndExit()
    {
        // Same local Roslyn approach as TASK-220. No restore or configurable executable.
        var runtime = RuntimeEnvironment.GetRuntimeDirectory();
        var root = Path.GetDirectoryName(Scratch)!;
        var sdk = JsonElement.Parse(File.ReadAllText(Path.Combine(root, "dotnet/global.json")))
            .GetProperty("sdk").GetProperty("version").GetString();
        var bin = AppContext.BaseDirectory;
        var assembly = Path.Combine(bin, "Task227.Peer.dll");
        ProcessStartInfo Info()
        {
            var info = new ProcessStartInfo(Path.GetFullPath("../../../dotnet.exe", runtime))
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = bin
            };
            info.Environment.Clear();
            info.Environment["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return info;
        }
        var build = Info();
        foreach (var arg in new[] { Path.GetFullPath($"../../../sdk/{sdk}/Roslyn/bincore/csc.dll", runtime),
            "/nologo", "/noconfig", "/nostdlib", "/nullable:enable", "/out:" + assembly,
            "/reference:" + Path.Combine(bin, "MahjongCodex.Codex.dll"),
            Path.Combine(root, "tests/TASK-227/Peer.cs"),
            Path.Combine(root, "dotnet/src/App/Runtime/Composition/SimulatedPeer.cs") })
            build.ArgumentList.Add(arg);
        foreach (var name in new[] { "System.Private.CoreLib", "System.Runtime", "System.Console",
            "System.Text.Json", "System.Collections", "System.Memory" })
            build.ArgumentList.Add("/reference:" + Path.Combine(runtime, name + ".dll"));
        using var compiler = Process.Start(build)!;
        if (!compiler.WaitForExit(15000)) { compiler.Kill(); throw new TimeoutException(); }
        Assert.Equal(0, compiler.ExitCode);

        var source = (ISyntheticDiscovery)Create("BuiltInLog");
        await using var owned = (IAsyncDisposable)source;
        var logs = (string)source.GetType().GetProperty("Root", Internal)!.GetValue(source)!;
        var start = source.GetType().GetMethod("Start", Internal)!
            .CreateDelegate<Action<Guid, string, CancellationToken>>(source);
        using var life = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var id = Assert.Single(await source.DiscoverAsync(logs, life.Token)).Id;
        var run = Info();
        run.RedirectStandardInput = run.RedirectStandardOutput = run.RedirectStandardError = true;
        run.StandardInputEncoding = new System.Text.UTF8Encoding(false);
        foreach (var arg in new[] { "exec", "--runtimeconfig",
            Path.Combine(bin, "MahjongCodex.App.Tests.runtimeconfig.json"), assembly })
            run.ArgumentList.Add(arg);
        using var child = Process.Start(run)!;
        using var monitor = Process.GetProcessById(child.Id);
        try
        {
            await using var pipe = new StdioTransport(child);
            int connections = 0;
            await using (var session = new SyntheticSession(new(new MonotonicClock(TimeProvider.System),
                TimeProvider.System, () => { Interlocked.Increment(ref connections); return pipe; }), true))
            {
                session.AttachDisplay(Path.Combine(Scratch, $"settings-{Guid.NewGuid():N}.json"), this);
                var table = await session.StartAsync(await source.BindAsync(id, life.Token), "hanchan", life.Token);
                start(id, "hanchan", life.Token);
                while (current.Turn?.Primary == null) await Task.Delay(10, life.Token);
                Assert.Equal(AdviceSource.Cloud, current.Turn.Primary.Source);
                Assert.Equal(table, current.Session);
                Assert.Equal(1, connections);
                life.Cancel();
                await session.StopAsync(table);
            }
            await pipe.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(monitor.HasExited);
        }
        finally
        {
            if (!monitor.HasExited) { monitor.Kill(); await monitor.WaitForExitAsync(); }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReselectAndMeasure(bool warm)
    {
        var source = (ISyntheticDiscovery)Create("BuiltInLog");
        var root = (string)source.GetType().GetProperty("Root", Internal)!.GetValue(source)!;
        var start = source.GetType().GetMethod("Start", Internal)!
            .CreateDelegate<Action<Guid, string, CancellationToken>>(source);
        var timings = new List<double>();
        var peers = new ConcurrentQueue<Probe>();
        var clock = new MonotonicClock(TimeProvider.System);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        async Task Until(Func<bool> check)
        {
            while (!check()) await Task.Delay(5, limit.Token);
        }
        await using (var owned = (IAsyncDisposable)source)
        await using (var session = new SyntheticSession(new(clock, TimeProvider.System, () =>
        {
            var peer = new Probe();
            peers.Enqueue(peer);
            return peer;
        }), warm))
        {
            session.AttachDisplay(Path.Combine(Scratch, $"settings-{Guid.NewGuid():N}.json"), this);
            for (int i = 0; i < 20; ++i)
            {
                var format = i % 2 == 0 ? "east_only" : "hanchan";
                using var life = CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
                var id = Assert.Single(await source.DiscoverAsync(root, life.Token)).Id;
                var binding = await source.BindAsync(id, life.Token);
                var path = await binding.VerifyPathAsync(life.Token);
                Assert.Equal(0, new FileInfo(path).Length);
                Assert.Throws<IOException>(() => File.OpenWrite(path));
                await Assert.ThrowsAsync<ArgumentException>(() => source.BindAsync(id, default));
                var table = await session.StartAsync(binding, format, life.Token);
                if (warm) await Until(() => peers.Count == i + 1 && peers.Last().Ready);
                var timer = Stopwatch.StartNew();
                start(id, format, life.Token);
                await Until(() => current.Session == table && current.Turn?.Primary != null);
                timings.Add(timer.Elapsed.TotalMilliseconds);
                var turn = current.Turn!;
                Assert.Equal(AdviceSource.Cloud, turn.Primary!.Source);
                Assert.Equal(turn.Key, turn.Akagi!.Key);
                Assert.True(turn.Allows(turn.Primary.Action));
                var peer = peers.Last();
                var request = Assert.Single(peer.Requests);
                Assert.Equal(format, request.GetProperty("state").GetProperty("match_format").GetString());
                Assert.Equal(new[] { "schema_version", "decision_id", "mode", "play_style", "state", "actions", "facts", "akagi" },
                    request.EnumerateObject().Select(p => p.Name));
                Assert.DoesNotContain("annotations", request.GetRawText());
                Assert.DoesNotContain("inspector.jsonl", request.GetRawText());
                Assert.True(clock.Now < turn.Deadline);
                Assert.Equal(turn.Key.DecisionId, request.GetProperty("decision_id").GetString());
                if (warm && i == 0)
                {
                    await Until(() => current.Turn == null && revoked.Contains(turn.Key));
                    await Until(() => current.Turn?.Primary != null);
                    Assert.NotEqual(turn.Key, current.Turn!.Key);
                    Assert.Equal(2, peer.Requests.Count);
                }
                life.Cancel();
                await session.StopAsync(table);
                Assert.Null(session.Current);
                Assert.True(peer.Closed);
                Assert.Equal(i + 1, peers.Count);
            }
        }
        Assert.False(Directory.Exists(root));
        timings.Sort();
        output.WriteLine($"warm={warm} n=20 P50={timings[9]:F2} P95={timings[18]:F2} max={timings[19]:F2} ms");
    }
}
