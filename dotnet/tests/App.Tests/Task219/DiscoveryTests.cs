using System.Runtime.InteropServices;
using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Discovery;
using MahjongCodex.Domain;
using MahjongCodex.WebStream;
using Xunit;

namespace MahjongCodex.App.Tests.Task219;

public sealed class DiscoveryTests : IDisposable
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool CreateHardLink(string name, string existing, IntPtr security);

    private const string Game = "{\"kind\":\"mjai_event\",\"ts_ms\":1,\"event\":{\"type\":\"start_game\",\"id\":2}}\n";
    private readonly SyntheticDiscovery discovery = new();
    private readonly string home, root, dir, file;

    public DiscoveryTests()
    {
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(repo.FullName, "tasks", "TASK-219.md")))
            repo = repo.Parent ?? throw new DirectoryNotFoundException();
        home = Path.Combine(repo.FullName, "scratch", "Task219", Guid.NewGuid().ToString("N"));
        root = Path.Combine(home, "合成", "logs");
        dir = Directory.CreateDirectory(Path.Combine(root, "private")).FullName;
        file = Path.Combine(dir, "inspector.jsonl");
        File.WriteAllText(file, Game);
    }

    public void Dispose() => Directory.Delete(home, true);
    private async Task<Guid> Scan() => Assert.Single(await discovery.DiscoverAsync(root, default)).Id;
    private async Task<ILogBinding> Bind() => await discovery.BindAsync(await Scan(), default);

    [Fact]
    public async Task MetadataOnlyAndReadDenied()
    {
        using var deny = File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var id = await Scan();
        var error = await Assert.ThrowsAsync<IOException>(() => discovery.BindAsync(id, default));
        Assert.Equal("stale", error.Message);
        Assert.Null(error.InnerException);
        deny.Dispose();
        await Assert.ThrowsAsync<ArgumentException>(() => discovery.BindAsync(id, default));
    }

    [Fact]
    public async Task ScopedChoicesAndDuplicateNames()
    {
        var old = await Scan();
        var other = Directory.CreateDirectory(Path.Combine(root, "private2"));
        File.Copy(file, Path.Combine(other.FullName, "inspector.jsonl"));
        var list = await discovery.DiscoverAsync(root, default);
        Assert.Equal(2, list.Count);
        Assert.Equal(2, list.Select(x => x.Label).Distinct().Count());
        Assert.All(list, x => Assert.DoesNotContain("private", x.ToString()));
        foreach (var foreign in new[] { old, Guid.Empty, Guid.NewGuid() })
            await Assert.ThrowsAsync<ArgumentException>(() => discovery.BindAsync(foreign, default));
        await Assert.ThrowsAsync<ArgumentException>(() => new SyntheticDiscovery().BindAsync(list[0].Id, default));
        await using var binding = await discovery.BindAsync(list[1].Id, default);
        Assert.Equal(list[1].Id, binding.CandidateId);
        Assert.Equal(other.FullName, Path.GetDirectoryName(await binding.VerifyPathAsync(default)));
        await Assert.ThrowsAsync<ArgumentException>(() => discovery.BindAsync(list[0].Id, default));
        await Assert.ThrowsAsync<ArgumentException>(() => discovery.DiscoverAsync(Path.Combine(home, "logs"), default));
    }

    [Fact]
    public async Task RejectUnsafeRootsAndSkipUnknownChildren()
    {
        foreach (var path in new[] { "", "logs", @"\\server\logs", @"\\?\D:\logs", home,
            Path.Combine(root, "..", "logs"), root + ":stream", Path.Combine(home, "cache", "logs"),
            Path.Combine(home, "a~1", "logs"), Path.Combine(home, "missing", "logs") })
        {
            var ex = await Assert.ThrowsAsync<IOException>(() => new SyntheticDiscovery().DiscoverAsync(path, default));
            Assert.Equal("pick_logs", ex.Message);
            Assert.Null(ex.InnerException);
        }
        File.Move(file, file + ".other");
        foreach (string name in new[] { "private/nested", "chrome", "profile", "default", "sensitive" })
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(root, name)).FullName, "inspector.jsonl"), Game);
        Directory.CreateDirectory(file);
        Assert.Empty(await discovery.DiscoverAsync(root, default));
    }

    [Theory]
    [InlineData("file")]
    [InlineData("session")]
    [InlineData("root")]
    [InlineData("ancestor")]
    public async Task ReplacementBeforeBind(string target)
    {
        var id = await Scan();
        if (target == "file")
        {
            File.Move(file, file + ".old");
            File.WriteAllText(file, Game);
        }
        else
        {
            var folder = target == "session" ? dir : target == "root" ? root : Path.GetDirectoryName(root)!;
            Directory.Move(folder, folder + ".old");
            Directory.CreateDirectory(folder);
            if (target == "session") File.Move(Path.Combine(folder + ".old", "inspector.jsonl"), file);
            else
            {
                string child = target == "root" ? "private" : "logs";
                Directory.Move(Path.Combine(folder + ".old", child), Path.Combine(folder, child));
            }
        }
        await Assert.ThrowsAsync<IOException>(() => discovery.BindAsync(id, default));
    }

    [Fact]
    public async Task LinksRejected()
    {
        var copy = Path.Combine(home, "copy");
        Assert.True(CreateHardLink(copy, file, IntPtr.Zero));
        Assert.Empty(await discovery.DiscoverAsync(root, default));
        File.Delete(file);
        File.CreateSymbolicLink(file, copy);
        Assert.Empty(await discovery.DiscoverAsync(root, default));
        File.Delete(file);
        File.Move(copy, file);
        Directory.Move(dir, copy);
        Directory.CreateSymbolicLink(dir, copy);
        Assert.Empty(await discovery.DiscoverAsync(root, default));
        Directory.Move(root, root + ".old");
        Directory.CreateSymbolicLink(root, root + ".old");
        await Assert.ThrowsAsync<IOException>(() => discovery.DiscoverAsync(root, default));
    }

    [Fact]
    public async Task SwapAfterVerifyBeforeInitialAnchor()
    {
        await using var binding = await Bind();
        await binding.VerifyPathAsync(default);
        File.Move(file, file + ".old");
        File.WriteAllText(file, Game);
        Assert.Throws<IOException>(() => SyntheticDiscovery.OpenTail(binding, default));
        await Assert.ThrowsAsync<IOException>(async () => await binding.VerifyPathAsync(default));
    }

    [Theory]
    [InlineData("rotation")]
    [InlineData("link")]
    [InlineData("truncate")]
    [InlineData("regrow")]
    [InlineData("denied")]
    [InlineData("directory")]
    public async Task AfterVerifyDisconnectOnce(string failure)
    {
        await using var binding = await Bind();
        await using var tail = SyntheticDiscovery.OpenTail(binding, default);
        Assert.False(Assert.Single(await tail.PollAsync(default, default)).Live);
        Assert.Empty(await tail.PollAsync(default, default));
        File.AppendAllText(file, Game);
        Assert.True(Assert.Single(await tail.PollAsync(default, default)).Live);
        await binding.VerifyPathAsync(default);
        using var deny = failure == "denied" ? File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None) : null;
        if (failure == "rotation")
        {
            File.Move(file, file + ".old");
            File.WriteAllText(file, Game + Game + Game);
        }
        if (failure == "link")
        {
            File.Move(file, file + ".old");
            File.CreateSymbolicLink(file, file + ".old");
        }
        if (failure == "truncate") File.WriteAllText(file, Game);
        if (failure == "regrow") File.WriteAllText(file, " " + Game + Game + Game);
        if (failure == "directory")
        {
            Directory.Move(dir, dir + ".old");
            Directory.CreateDirectory(dir);
            File.Move(Path.Combine(dir + ".old", "inspector.jsonl"), file);
        }
        var reset = Assert.Single(await tail.PollAsync(default, default));
        Assert.Equal(RowKind.Reset, reset.Kind);
        deny?.Dispose();
        Assert.Empty(await tail.PollAsync(default, default));
        await Assert.ThrowsAsync<IOException>(async () => await binding.VerifyPathAsync(default));
    }

    [Fact]
    public async Task LegacyConstructorKeepsRotationSemantics()
    {
        await using var tail = new Tail(file);
        File.Move(file, file + ".old");
        File.WriteAllText(file, Game);
        var rows = await tail.PollAsync(default, default);
        Assert.Equal(2, rows.Length);
        Assert.Equal("replaced", rows[0].Data.GetProperty("reason").GetString());
        Assert.False(rows[1].Live);
    }

    [Fact]
    public async Task VerifyFailureRetiresEvenIfOriginalReturns()
    {
        await using var binding = await Bind();
        File.Move(file, file + ".old");
        await Assert.ThrowsAsync<IOException>(async () => await binding.VerifyPathAsync(default));
        File.Move(file + ".old", file);
        Assert.Throws<IOException>(() => SyntheticDiscovery.OpenTail(binding, default));
    }

    [Fact]
    public async Task CancellationAndRelease()
    {
        var cancelled = new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => discovery.DiscoverAsync(root, cancelled));
        var id = await Scan();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => discovery.BindAsync(id, cancelled));
        await using var binding = await discovery.BindAsync(id, default);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await binding.VerifyPathAsync(cancelled));
        Assert.ThrowsAny<OperationCanceledException>(() => SyntheticDiscovery.OpenTail(binding, cancelled));
        await using var tail = SyntheticDiscovery.OpenTail(binding, default);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await tail.PollAsync(default, cancelled));
        await binding.DisposeAsync();
        await Assert.ThrowsAsync<IOException>(async () => await binding.VerifyPathAsync(default));
        Assert.Equal(RowKind.Reset, Assert.Single(await tail.PollAsync(default, default)).Kind);
    }
}
