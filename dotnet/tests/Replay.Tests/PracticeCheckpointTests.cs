using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;
using static MahjongCodex.Replay.PracticeJournal;

namespace MahjongCodex.Replay.Tests;

public sealed class PracticeCheckpointTests : IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,
        "../../../../../../scratch", $"task407-{Guid.NewGuid():N}")).FullName;
    private readonly Guid a = Guid.NewGuid(), b = Guid.NewGuid();
    private string Folder => Path.Combine(root, "practice-checkpoints-v1");
    private string PathOf(Guid id) => Path.Combine(Folder, $"{id:N}.mcp");
    private static PracticeGame Legacy => new("east_only", 1, [new(1, 5, "0p", true, null, null)]);
    private static PracticeGame Opening => new("hanchan", 1, [])
    {
        Self = 2,
        Details = [],
        Rounds = [new("E", 1, 0, [25000, 25000, 25000, 25000], null, "unknown")]
    };
    private static PracticeGame Detailed => Opening with
    {
        Plays = Legacy.Plays,
        Recoveries = 2,
        Details = [new("normal", null, false, null, 1200, ["1s", "0p"], "0p", ["3p"]) { MissReason = "no_match" }]
    };
    private static PracticeGame Operations => Detailed with
    {
        Operations = [new(1, 4, 5, "tsumo", 2, "0p", "choice",
            ["discard:0p:draw", "discard:1s:hand"], null, "discard:0p:draw", "observed", null, null, 1200)]
    };

    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public void OpeningIsCheckpointOnlyAndClearIsIdempotent()
    {
        Assert.Null(OpenCheckpoint(root, a));
        Assert.Empty(Checkpoints(root));
        ClearCheckpoint(root, a);
        Assert.False(Directory.Exists(Folder));
        SaveCheckpoint(root, a, Opening);
        Assert.Equal(JsonSerializer.Serialize(Opening), JsonSerializer.Serialize(OpenCheckpoint(root, a)));
        Assert.Throws<InvalidDataException>(() => Save(root, Opening));
        Assert.Empty(History(root));
        Assert.False(Directory.Exists(Path.Combine(root, "practice-journal-v1")));
        ClearCheckpoint(root, a);
        ClearCheckpoint(root, a);
        Assert.Empty(Checkpoints(root));
    }

    [Fact]
    public void AllVersionsRemainIndependentOfOfficialSlots()
    {
        SaveCheckpoint(root, b, Opening);
        int slot = 0;
        foreach (var g in new[] { Legacy, Detailed, Operations })
        {
            Assert.Equal(++slot, Save(root, g));
            SaveCheckpoint(root, a, g);
            Assert.Equal(JsonSerializer.Serialize(g), JsonSerializer.Serialize(OpenCheckpoint(root, a)));
            Assert.Equal(new[] { a, b }.Order(), Checkpoints(root));
            Assert.Empty(OpenCheckpoint(root, b)!.Plays);
            Assert.Equal(slot, History(root).Count);
        }
        ClearCheckpoint(root, a);
        Assert.Equal(b, Assert.Single(Checkpoints(root)));
        Assert.Null(OpenCheckpoint(root, a));
        Assert.Equal([3L, 2, 1], History(root).Select(h => h.Slot));
        Assert.Equal(JsonSerializer.Serialize(Operations), JsonSerializer.Serialize(Open(root, 3)));
    }

    [Fact]
    public void InvalidGamesCannotReplaceSavedCheckpoint()
    {
        SaveCheckpoint(root, a, Legacy);
        var before = File.ReadAllBytes(PathOf(a));
        foreach (var bad in new[]{Legacy with{Plays=[]}, Opening with{Details=null}, Opening with{Rounds=[]},
            Opening with{Operations=[]}, Detailed with{Plays=[]}, Detailed with{Format="private/path"},
            Detailed with{Details=[Detailed.Details![0] with{MissReason="raw_event"}]},
            Operations with{Operations=[Operations.Operations![0] with{Choices=["pass","private"]}]}})
            Assert.Throws<InvalidDataException>(() => SaveCheckpoint(root, a, bad));
        Assert.Throws<InvalidDataException>(() => SaveCheckpoint(root, Guid.Empty, Legacy));
        Assert.Equal(before, File.ReadAllBytes(PathOf(a)));
        Assert.Single(Directory.GetFiles(Folder));
    }

    [Fact]
    public void FailedReplaceAndAbandonedTempPreservePreviousGame()
    {
        SaveCheckpoint(root, a, Legacy);
        File.WriteAllText(Path.Combine(Folder, $"{Guid.NewGuid():N}.tmp"), "partial");
        using (File.Open(PathOf(a), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.True(Record.Exception(() => SaveCheckpoint(root, a, Operations)) is IOException or UnauthorizedAccessException);
        Assert.Equal("east_only", OpenCheckpoint(root, a)!.Format);
        Assert.Equal(a, Assert.Single(Checkpoints(root)));
        Assert.Single(Directory.GetFiles(Folder, "*.tmp"));
        SaveCheckpoint(root, a, Operations);
        Assert.Single(OpenCheckpoint(root, a)!.Operations!);
    }

    [Fact]
    public void RejectsSwappedCorruptOversizedAndRechecksummedRecords()
    {
        SaveCheckpoint(root, a, Detailed);
        SaveCheckpoint(root, b, Operations);
        var data = File.ReadAllBytes(PathOf(a));
        string json = Encoding.UTF8.GetString(data[20..^32]);
        byte[] WithBody(string text)
        {
            byte[] body = [.. data[..20], .. Encoding.UTF8.GetBytes(text)];
            return [.. body, .. SHA256.HashData(body)];
        }
        foreach (var bad in new byte[][]{[],data[..^1],new byte[2*1024*1024+21],File.ReadAllBytes(PathOf(b)),
            WithBody(json.Replace("no_match","raw_input")),WithBody("{\"Path\":\"hidden\","+json[1..]),
            WithBody(json.Replace("\"Version\":2","\"Version\":3"))})
        {
            File.WriteAllBytes(PathOf(a), bad);
            Assert.Null(OpenCheckpoint(root, a));
            Assert.Equal(b, Assert.Single(Checkpoints(root)));
        }
        ClearCheckpoint(root, a);
        Assert.False(File.Exists(PathOf(a)));
        Assert.NotNull(OpenCheckpoint(root, b));
    }

    [Fact]
    public void TraversalJunctionAndHardLinksAreRejected()
    {
        string parent = Path.Combine(root, "x", "..");
        Assert.Throws<InvalidDataException>(() => SaveCheckpoint(parent, a, Legacy));
        Assert.Throws<InvalidDataException>(() => ClearCheckpoint(parent, a));
        var other = Directory.CreateDirectory(Path.Combine(root, "other")).FullName;
        using var link = Process.Start(new ProcessStartInfo("cmd.exe",
            $"/d /c mklink /J \"{Folder}\" \"{other}\"")
        { CreateNoWindow = true })!;
        link.WaitForExit();
        Assert.Equal(0, link.ExitCode);
        try
        {
            Assert.Throws<InvalidDataException>(() => SaveCheckpoint(root, a, Legacy));
            Assert.Throws<InvalidDataException>(() => OpenCheckpoint(root, a));
            Assert.Throws<InvalidDataException>(() => Checkpoints(root));
            Assert.Throws<InvalidDataException>(() => ClearCheckpoint(root, a));
            Assert.Empty(Directory.GetFiles(other));
        }
        finally { Directory.Delete(Folder); }
        SaveCheckpoint(root, a, Legacy);
        Assert.True(CreateHardLinkW(PathOf(b), PathOf(a), IntPtr.Zero));
        Assert.Empty(Checkpoints(root));
        Assert.Throws<InvalidDataException>(() => SaveCheckpoint(root, b, Opening));
        Assert.Throws<InvalidDataException>(() => ClearCheckpoint(root, b));
        Assert.True(File.Exists(PathOf(b)));
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CreateHardLinkW(string path, string existing, IntPtr security);
}
