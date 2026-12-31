using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Xunit;

namespace MahjongCodex.Replay.Tests;

public sealed class MatchJournalTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateDirectory(
        Path.Combine(AppContext.BaseDirectory, "../../../../../../scratch", $"task400-{Guid.NewGuid():N}"));
    private string Folder => Path.Combine(root.FullName, "match-journal-v1");
    private static readonly int[] Scores = [21500, 20000, 37900, 20600];

    public void Dispose() => root.Delete(recursive: true);

    private void Save() => MatchJournal.Save(root.FullName, "demo-01", "east_only", 480, [3, 11], Scores);
    private string? Read() => MatchJournal.Load(root.FullName, (_, _, _, _, _) => true);

    [Fact]
    public void HistoryIsAppendOnlyAndIndependentOfPreferences()
    {
        var prefs = Path.Combine(root.CreateSubdirectory("config").FullName, "demo.json");
        File.WriteAllText(prefs, "228");
        Assert.Null(Read());
        Assert.False(Directory.Exists(Folder));
        Save();
        var first = Directory.GetFiles(Folder).Single();
        var original = File.ReadAllBytes(first);
        Save();
        MatchJournal.Save(root.FullName, "demo-20", "hanchan", 830, [3, 9, 490], [49000, 26100, 18200, 6700]);
        Assert.Equal(3, Directory.GetFiles(Folder).Length);
        Assert.Equal(original, File.ReadAllBytes(first));
        using var record = JsonDocument.Parse(original);
        Assert.Equal(5, record.RootElement.EnumerateObject().Count());
        Assert.Equal("demo-20", MatchJournal.Load(root.FullName, (id, format, count, seq, scores) =>
            id == "demo-20" && format == "hanchan" && count == 830 && seq.SequenceEqual([3L, 9, 490])
            && scores.SequenceEqual([49000, 26100, 18200, 6700])));
        Assert.Null(MatchJournal.Load(root.FullName, (id, _, _, _, _) => id == "demo-01"));
        Assert.Equal("228", File.ReadAllText(prefs));
    }

    [Fact]
    public void RejectBadInputBeforeWriting()
    {
        void Reject(string id = "demo-01", string format = "east_only", int count = 480,
            long[]? seq = null, int[]? scores = null) =>
            Assert.Throws<InvalidDataException>(() =>
                MatchJournal.Save(root.FullName, id, format, count, seq ?? [3, 11], scores ?? Scores));
        foreach (string id in new[] { "../demo-01", "demo-1", "demo-00", "demo-21", "demo-01/" }) Reject(id);
        Reject(format: "east");
        Reject(format: "hanchan");
        Reject(count: 0);
        Reject(count: int.MaxValue);
        foreach (long[] seq in new long[][] { [], [0], [1], [3, 3], [7, 5], [480], [long.MaxValue] }) Reject(seq: seq);
        Reject(scores: [100000]);
        Reject(scores: [0, 0, 0, 0]);
        Reject(scores: [1, 99999, 0, 0]);
        Reject(scores: [int.MaxValue, int.MaxValue, 1, 1]);
        Assert.False(Directory.Exists(Folder));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("{\"MatchId\":null}")]
    [InlineData("{\"MatchId\":\"demo-01\",\"Format\":\"east_only\",\"EventCount\":480,\"Sequences\":[3,3],\"Scores\":[25000,25000,25000,25000]}")]
    public void BrokenLatestDoesNotReopenOlderMatch(string corrupt)
    {
        Save();
        Save();
        var latest = Directory.GetFiles(Folder).Order().Last();
        File.WriteAllText(latest, corrupt);
        Assert.Throws<InvalidDataException>(() => MatchJournal.Load(root.FullName,
            (_, _, _, _, _) => throw new Exception("unexpected callback")));
    }

    [Fact]
    public void RejectDuplicateUnknownAndLargeDocuments()
    {
        Save();
        var path = Directory.GetFiles(Folder).Single();
        string json = File.ReadAllText(path);
        foreach (string bad in new[] { "{\"MatchId\":\"demo-01\"," + json[1..], "{\"Advice\":[]," + json[1..],
            json.PadRight(65537) })
        {
            File.WriteAllText(path, bad);
            Assert.Throws<InvalidDataException>(() => Read());
        }
    }

    [Fact]
    public void InterruptedSaveAndFailedCommitKeepPreviousEntry()
    {
        Save();
        File.WriteAllText(Path.Combine(Folder, $"{Guid.NewGuid():N}.tmp"), "{");
        Assert.Equal("demo-01", Read());
        var obstacle = Path.Combine(Folder, "0000000000000002.json");
        Directory.CreateDirectory(obstacle);
        Assert.Throws<InvalidDataException>(Save);
        Directory.Delete(obstacle);
        Assert.Equal(2, Directory.GetFiles(Folder).Length);
        Assert.Equal("demo-01", Read());
    }

    [Fact]
    public void RejectParentTraversalAndDirectoryLink()
    {
        Assert.Throws<InvalidDataException>(() => MatchJournal.Save(Path.Combine(root.FullName, "a", ".."),
            "demo-01", "east_only", 480, [3], Scores));
        var other = root.CreateSubdirectory("other");
        if (OperatingSystem.IsWindows())
        {
            using var link = Process.Start(new ProcessStartInfo("cmd.exe",
                $"/d /c mklink /J \"{Folder}\" \"{other.FullName}\"") { CreateNoWindow = true })!;
            link.WaitForExit();
            Assert.Equal(0, link.ExitCode);
        }
        else Directory.CreateSymbolicLink(Folder, other.FullName);
        Assert.Throws<InvalidDataException>(Save);
        Assert.Throws<InvalidDataException>(() => Read());
        Assert.Throws<InvalidDataException>(() => MatchJournal.Load(Path.Combine(Folder, "sub"),
            (_, _, _, _, _) => true));
        Assert.Empty(other.GetFileSystemInfos());
        Directory.Delete(Folder);
    }

    [Fact]
    public void RejectLinkedRecord()
    {
        Save();
        var file = Directory.GetFiles(Folder).Single();
        var next = Path.Combine(Folder, "0000000000000002.json");
        if (OperatingSystem.IsWindows()) Assert.True(CreateHardLinkW(next, file, IntPtr.Zero));
        else File.CreateSymbolicLink(next, file);
        Assert.Throws<InvalidDataException>(() => Read());
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CreateHardLinkW(string path, string existing, IntPtr security);
}
