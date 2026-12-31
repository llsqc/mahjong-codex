using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Modes;
using MahjongCodex.Desktop;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.App.Tests.Task218;

public sealed class StartupTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateDirectory(
        Path.GetFullPath("../../../../../../scratch/Task218/" + Guid.NewGuid().ToString("N"), AppContext.BaseDirectory));
    private string Demo => Path.Combine(root.FullName, "demo-v1");
    private string Config => Path.Combine(root.FullName, "config", "demo.json");
    private readonly List<string> calls = [];

    public void Dispose() => root.Delete(true);

    private Task<StartupMode> Run(string[] args, Func<CancellationToken, Task>? synthetic = null,
        CancellationToken token = default) => StartupRouter.RunAsync(root.FullName, args,
        (directory, _) => { calls.Add(directory); return Task.CompletedTask; },
        () => { calls.Add("assistant"); return Task.CompletedTask; }, synthetic, token);

    [Fact]
    public async Task DefaultPreservesUnpackagedFallbackAndPlayback()
    {
        Assert.Equal(StartupMode.Assistant, await Run([]));
        Directory.CreateDirectory(Demo);
        Assert.Equal(StartupMode.Playback, await Run([], _ => throw new InvalidOperationException()));
        Assert.Equal(["assistant", Demo], calls);
        Assert.False(File.Exists(Config));
    }

    [Fact]
    public async Task PortableNeverFallsBackAndRejectsSavedSource()
    {
        File.WriteAllText(Path.Combine(root.FullName, "portable.flag"), "");
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => Run([]));
        Assert.Empty(calls);
        Directory.CreateDirectory(Demo);
        Assert.Equal(StartupMode.Playback, await Run([]));
        DemoTurn turn = new(1, new(new(1, "hand", 1), TableSourceKind.AkagiLog), []);
        DemoMatch match = new("test", "test", "east_only", "test",
            [new("hand", [turn], "", [], [])], [], 1);
        using var controller = new DemoController([match], new MonotonicClock(TimeProvider.System));
        StartupPolicy.ConfigureDemo(controller, root.FullName);
        Assert.True(File.Exists(Config));
        Assert.Null(controller.Current.Preferences!.Source);
        var saved = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Config))!.AsObject();
        saved["Source"] = (int)TableSourceKind.AkagiLog;
        saved["MatchFormat"] = "east_only";
        var invalid = saved.ToJsonString();
        File.WriteAllText(Config, invalid);
        Assert.Throws<SettingsException>(() => StartupPolicy.ConfigureDemo(controller, root.FullName));
        Assert.Equal(invalid, File.ReadAllText(Config));
    }

    [Fact]
    public async Task DamagedDemoDoesNotSwitchToAnotherSource()
    {
        Directory.CreateDirectory(Demo);
        await Assert.ThrowsAsync<InvalidDataException>(() => StartupRouter.RunAsync(root.FullName, [],
            (_, _) => throw new InvalidDataException(), () => throw new InvalidOperationException(),
            _ => throw new InvalidOperationException(), default));
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--live")]
    [InlineData("--akagi")]
    [InlineData("--steam")]
    [InlineData("--synthetic-log=inspector.jsonl")]
    public async Task RejectsUnknownOrRealRequests(string arg)
    {
        Directory.CreateDirectory(Demo);
        Assert.Equal(StartupMode.InvalidArguments, await Run([arg], _ => throw new InvalidOperationException()));
        Assert.Empty(calls);
    }

    [Fact]
    public async Task NoImplicitSelectionOrFallback()
    {
        Directory.CreateDirectory(Demo);
        Assert.Equal(StartupMode.Unavailable, await Run(["--synthetic-log"]));
        Assert.Equal(StartupMode.InvalidArguments,
            await Run(["--synthetic-log", "inspector.jsonl"], _ => throw new InvalidOperationException()));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Run(["--synthetic-log"], _ => throw new InvalidOperationException()));
        Assert.Empty(calls);
    }

    [Fact]
    public async Task InjectedSessionSwitchRetiresOldGenerationAndCancellationClosesHost()
    {
        var folder = root.CreateSubdirectory("logs/session");
        var path = Path.Combine(folder.FullName, "inspector.jsonl");
        File.WriteAllText(path, "");
        using var stop = new CancellationTokenSource();
        var time = TimeProvider.System;
        var services = new SessionServices(new MonotonicClock(time), time,
            () => throw new InvalidOperationException());
        var model = new ShellViewModel(services.Clock, action => action());
        var host = new OfflineHost(model, services.Clock, services.Timers, services.Connect);
        async Task Select(CancellationToken token)
        {
            await using var owned = host;
            await host.BindLogAsync(path, "east_only");
            var first = Assert.IsType<TableSession>(host.Session);
            await host.BindLogAsync(path, "hanchan");
            var second = Assert.IsType<TableSession>(host.Session);
            Assert.True(second.Generation > first.Generation);
            await host.StopAsync(first);
            Assert.Equal(second, host.Session);
            stop.Cancel();
            token.ThrowIfCancellationRequested();
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(["--synthetic-log"], Select, stop.Token));
        Assert.Null(host.Session);
        Assert.Null(host.ActiveKey);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Run(["--synthetic-log"], _ => throw new InvalidOperationException(), stop.Token));
        Assert.Empty(calls);
        Assert.Equal(StartupMode.SyntheticLog, await Run(["--synthetic-log"], _ => Task.CompletedTask));
        Assert.Equal(StartupMode.Assistant, await Run([]));
        Assert.Equal(["assistant"], calls);
    }
}
