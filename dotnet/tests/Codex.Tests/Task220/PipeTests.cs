using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using MahjongCodex.Codex.Transport;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Codex.Tests.Task220;

// Compile the standalone peer with the pinned SDK, without a project or package restore.
public sealed class PeerFixture
{
    internal readonly string Assembly;
    public PeerFixture()
    {
        string runtime = RuntimeEnvironment.GetRuntimeDirectory();
        string root = Path.GetFullPath("../../../../../..", AppContext.BaseDirectory);
        string sdk = JsonElement.Parse(File.ReadAllText(Path.Combine(root, "dotnet/global.json")))
            .GetProperty("sdk").GetProperty("version").GetString()!;
        string dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "task 220")).FullName;
        Assembly = Path.Combine(dir, "Jsonl.SimulatedPeer.dll");
        var start = new ProcessStartInfo(Path.GetFullPath("../../../dotnet.exe", runtime))
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir,
            ArgumentList =
            {
                Path.GetFullPath($"../../../sdk/{sdk}/Roslyn/bincore/csc.dll", runtime),
                "/nologo", "/noconfig", "/nostdlib", "/nullable:enable", "/out:" + Assembly,
                Path.Combine(root, "tests/TASK-220/Peer.cs")
            }
        };
        start.Environment.Clear();
        start.Environment["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        foreach (var name in new[] { "System.Private.CoreLib", "System.Runtime", "System.Console",
            "System.Text.Json", "System.Threading.Thread", "System.Memory" })
            start.ArgumentList.Add("/reference:" + Path.Combine(runtime, name + ".dll"));
        using var compiler = Process.Start(start)!;
        if (!compiler.WaitForExit(15000)) { compiler.Kill(); throw new TimeoutException(); }
        Assert.Equal(0, compiler.ExitCode);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "MahjongCodex.Codex.Tests.runtimeconfig.json"),
            Path.ChangeExtension(Assembly, ".runtimeconfig.json"), true);
    }

    internal StdioTransport Open(string scenario)
    {
        var info = new ProcessStartInfo(Path.GetFullPath("../../../dotnet.exe", RuntimeEnvironment.GetRuntimeDirectory()))
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(Assembly)!,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new System.Text.UTF8Encoding(false),
            ArgumentList = { "exec", Assembly, scenario }
        };
        info.Environment.Clear();
        info.Environment["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var process = Process.Start(info)!;
        try { return new StdioTransport(process); }
        catch
        {
            using (process)
            {
                if (!process.HasExited) process.Kill();
                process.WaitForExit();
            }
            throw;
        }
    }
}

public class PipeTests(PeerFixture fixture) : IClassFixture<PeerFixture>
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(6);

    [Fact]
    public void LaunchDescriptionOnly()
    {
        var launch = new CodexLaunch(@"Z:\synthetic folder\codex.exe", @"Z:\isolated");
        Assert.Equal("launch_denied", Assert.Throws<CodexFailure>(() => launch.CreateStartInfo()).Code);
        var info = launch.CreateStartInfo(authorized: true);
        Assert.Equal(launch.Executable, info.FileName);
        Assert.Equal(launch.WorkingDirectory, info.WorkingDirectory);
        Assert.False(info.UseShellExecute);
        Assert.True(info.CreateNoWindow && info.RedirectStandardInput &&
            info.RedirectStandardOutput && info.RedirectStandardError);
        Assert.Empty(info.Arguments);
        Assert.Equal(["SystemRoot"], info.Environment.Keys.ToArray());
        Assert.Equal(["app-server", "--stdio", "-c", "model_provider=\"openai\"", "-c", "web_search=\"disabled\"",
            "-c", "project_doc_max_bytes=0", "-c", "mcp_servers={}", "--disable", "apps", "--disable", "plugins",
            "--disable", "hooks", "--disable", "shell_tool", "--disable", "unified_exec", "--disable", "multi_agent",
            "--disable", "shell_snapshot", "--disable", "browser_use", "--disable", "browser_use_external",
            "--disable", "computer_use"], info.ArgumentList.ToArray());
    }

    [Theory]
    [InlineData("codex.exe", @"Z:\isolated")]
    [InlineData(@"Z:\cmd.exe", @"Z:\isolated")]
    [InlineData(@"Z:\codex.exe", ".")]
    [InlineData(@"\\synthetic\share\codex.exe", @"Z:\isolated")]
    public void RejectUnsafeDescription(string exe, string cwd)
    {
        var launch = new CodexLaunch(exe, cwd);
        Assert.Equal("launch_denied", Assert.Throws<CodexFailure>(() => launch.CreateStartInfo(true)).Code);
    }

    [Fact]
    public void MissingPipes()
    {
        using var process = new Process();
        Assert.Equal("pipes_required", Assert.Throws<CodexFailure>(() => new StdioTransport(process)).Code);
    }

    [Theory]
    [InlineData(true, "timeout")]
    [InlineData(false, "cancelled")]
    public async Task CancelHandshake(bool deadline, string expected)
    {
        await using var peer = fixture.Open("silent");
        var timers = new Timers();
        using var client = new DecisionClient(() => peer, new ManualClock(), timers, _ => Limit);
        var request = Request.FromFixture(Fixtures.Load()["domain.legacy"].Input.GetRawText());
        using var cancel = new CancellationTokenSource();
        var pending = client.AskAsync(request, cancel.Token).AsTask();
        Assert.False(pending.IsCompleted);
        if (deadline) timers.Fire();
        else cancel.Cancel();
        var error = await Assert.ThrowsAsync<CodexFailure>(() => pending.WaitAsync(Limit));
        Assert.Equal(expected, error.Code);
        Assert.False(client.TurnSent);
        await peer.DisposeAsync().AsTask().WaitAsync(Limit);
    }

    [Fact]
    public async Task FragmentedUtf8AndStderrPressure()
    {
        await using var peer = fixture.Open("echo");
        using var timeout = new CancellationTokenSource(Limit);
        const string line = "\"牌🀄\"";
        await peer.WriteAsync(line, timeout.Token);
        Assert.Equal(line, await peer.ReadAsync(timeout.Token));
        Assert.Equal("{}", await peer.ReadAsync(timeout.Token));
        Assert.Null(await peer.ReadAsync(timeout.Token));
    }

    [Fact]
    public async Task ExactLimit()
    {
        await using var peer = fixture.Open("limit");
        Assert.Equal(StdioTransport.MaxBytes, (await peer.ReadAsync(default).WaitAsync(Limit))!.Length);
    }

    [Theory]
    [InlineData("partial", "truncated_frame")]
    [InlineData("utf8", "invalid_utf8")]
    [InlineData("large", "frame_too_large")]
    public async Task RejectFrame(string scenario, string code)
    {
        await using var peer = fixture.Open(scenario);
        var error = await Assert.ThrowsAsync<CodexFailure>(() => peer.ReadAsync(default).WaitAsync(Limit));
        Assert.Equal(code, error.Code);
        Assert.DoesNotContain("PRIVATE", error.ToString());
        Assert.Null(error.InnerException);
    }

    [Theory]
    [InlineData("multi", "invalid_frame")]
    [InlineData("large", "frame_too_large")]
    [InlineData("utf8", "invalid_utf8")]
    public async Task RejectWrite(string scenario, string code)
    {
        await using var peer = fixture.Open("echo");
        string line = scenario switch { "multi" => "{}\n{}", "large" => new string('字', 400000), _ => "\ud800" };
        var error = await Assert.ThrowsAsync<CodexFailure>(() => peer.WriteAsync(line, default));
        Assert.Equal(code, error.Code);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task AbortBlockedPipe(bool write, bool dispose)
    {
        await using var peer = fixture.Open("stall");
        using var process = Process.GetProcessById(int.Parse((await peer.ReadAsync(default).WaitAsync(Limit))!));
        using var cancel = new CancellationTokenSource();
        Task pending = write ? peer.WriteAsync(new string('x', 900000), cancel.Token) : peer.ReadAsync(cancel.Token);
        Assert.False(pending.IsCompleted);
        if (dispose) peer.Dispose();
        else cancel.Cancel();
        var error = await Record.ExceptionAsync(() => pending.WaitAsync(Limit));
        if (!dispose) Assert.IsAssignableFrom<OperationCanceledException>(error);
        else Assert.True(error is null or CodexFailure);
        await peer.DisposeAsync().AsTask().WaitAsync(Limit);
        Assert.True(process.HasExited);
    }

    [Theory]
    [InlineData("rpc", null, true)]
    [InlineData("drop", "disconnected", true)]
    [InlineData("bad", "invalid_rpc", false)]
    public async Task ClientTranscript(string mode, string? code, bool sent)
    {
        var sample = Fixtures.Load()["domain.legacy"];
        var request = Request.FromFixture(sample.Input.GetRawText());
        int starts = 0;
        await using var peer = fixture.Open(mode);
        using var client = new DecisionClient(() => { starts++; return peer; },
            new ManualClock(), TimeProvider.System, _ => Limit);
        if (code == null)
        {
            var answer = await client.AskAsync(request, default);
            Assert.True(JsonElement.DeepEquals(sample.Expected.GetProperty("answer"), answer.Json));
        }
        else
        {
            var error = await Assert.ThrowsAsync<CodexFailure>(() => client.AskAsync(request, default).AsTask());
            Assert.Equal(code, error.Code);
            Assert.DoesNotContain("PRIVATE", error.ToString());
        }
        Assert.Equal(sent, client.TurnSent);
        var duplicate = await Assert.ThrowsAsync<CodexFailure>(() => client.AskAsync(request, default).AsTask());
        Assert.Equal("duplicate_or_stale", duplicate.Code);
        Assert.Equal(1, starts);
    }
}
