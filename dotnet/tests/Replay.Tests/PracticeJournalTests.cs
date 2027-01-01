using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace MahjongCodex.Replay.Tests;

public sealed class PracticeJournalTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,
        "../../../../../../scratch", $"task403-{Guid.NewGuid():N}"));
    private string Folder => Path.Combine(root.FullName, "practice-journal-v1");
    private string Slot(int slot) => Path.Combine(Folder, $"{slot:D16}.mcj");
    private static PracticeDiscard First => new(1, 3, "0m", false, "0m", true);
    private static PracticeGame Game => new("east_only", 4, [First, new(3, 51, "7z", true, null, null)]);
    private long Save(PracticeGame game) => PracticeJournal.Save(root.FullName, game);
    private PracticeGame? Open(long slot) => PracticeJournal.Open(root.FullName, slot);
    private IReadOnlyList<PracticeIndex> History() => PracticeJournal.History(root.FullName);
    public void Dispose() => root.Delete(true);

    [Fact]
    public void IndependentHistoryWithoutRenumbering()
    {
        var old = Path.Combine(root.CreateSubdirectory("match-journal-v1").FullName, "0000000000000001.json");
        File.WriteAllText(old, "unchanged");
        Assert.Empty(History());
        Assert.Null(Open(1));
        Assert.False(Directory.Exists(Folder));
        var game = Game;
        Assert.Equal(1, Save(game));
        game.Plays[0] = First with { Played = "5p" };
        Assert.Equal(2, Save(game with { Format = "hanchan", Hands = 8 }));
        Assert.Equal(Game.Plays, Open(1)!.Plays);
        Assert.Equal(game.Plays, Open(2)!.Plays);
        Assert.Equal([new PracticeIndex(2, "hanchan", 8, 2), new(1, "east_only", 4, 2)], History());
        Assert.Equal("unchanged", File.ReadAllText(old));
        Assert.Null(Open(-1));
        Assert.Null(Open(long.MaxValue));
    }

    [Fact]
    public void RejectsInvalidGamesBeforeCreatingDirectory()
    {
        void Reject(PracticeGame game) => Assert.Throws<InvalidDataException>(() => Save(game));
        Reject(Game with { Format = "east" });
        Reject(Game with { Hands = 0 });
        Reject(Game with { Hands = 257 });
        Reject(Game with { Plays = [] });
        Reject(Game with { Plays = null! });
        Reject(Game with { Plays = [null!] });
        Reject(Game with { Plays = new PracticeDiscard[4097] });
        foreach (var bad in new[] { First with { Hand = 0 }, First with { Hand = 5 }, First with { Seq = 0 },
            First with { Played = null! }, First with { Played = "m0" }, First with { Played = "0z" },
            First with { Suggested = "8z" }, First with { Suggested = null }, First with { SuggestedDrawn = null } })
            Reject(Game with { Plays = [bad] });
        Reject(Game with { Plays = [First, First] });
        Reject(Game with { Plays = [First, First with { Seq = 2 }] });
        Reject(Game with { Plays = [First with { Hand = 2 }, First with { Seq = 4 }] });
        Assert.False(Directory.Exists(Folder));
    }

    [Fact]
    public void CorruptAndInterruptedSlotsDoNotReplaceGames()
    {
        Save(Game);
        Save(Game);
        var bytes = File.ReadAllBytes(Slot(2));
        bytes[^1] ^= 1;
        File.WriteAllBytes(Slot(2), bytes);
        File.Copy(Slot(1), Slot(3));
        File.WriteAllBytes(Slot(4), new byte[1024 * 1024 + 1]);
        File.WriteAllText(Path.Combine(Folder, $"{Guid.NewGuid():N}.tmp"), "{");
        Assert.Null(Open(2));
        Assert.Null(Open(3));
        Assert.Null(Open(4));
        Assert.Equal(1, Assert.Single(History()).Slot);
        Assert.Equal(5, Save(Game));
        Assert.Equal([5L, 1], History().Select(x => x.Slot));
        Assert.Equal(bytes, File.ReadAllBytes(Slot(2)));
    }

    [Fact]
    public void StrictFieldsEvenWithMatchingDigest()
    {
        Save(Game);
        var original = File.ReadAllBytes(Slot(1));
        string json = Encoding.UTF8.GetString(original[..^32]);
        foreach (var bad in new[] { json.Replace("\"Version\":1", "\"Version\":2"),
            json.Replace("\"Played\":\"0m\"", "\"Played\":\"0z\""),
            json.Replace("\"Suggested\":null,", ""), json.Replace("\"Suggested\":null", "\"Suggested\":\"1s\""),
            "{\"Hidden\":true," + json[1..], "{\"Slot\":1," + json[1..] })
        {
            Assert.NotEqual(json, bad);
            var data = Encoding.UTF8.GetBytes(bad);
            File.WriteAllBytes(Slot(1), [.. data, .. SHA256.HashData(data)]);
            Assert.Null(Open(1));
            Assert.Empty(History());
        }
    }

    [Fact]
    public void RejectsTraversalAndLinks()
    {
        Assert.Throws<InvalidDataException>(() => PracticeJournal.Save(Path.Combine(root.FullName,"a",".."), Game));
        var outside = root.CreateSubdirectory("other");
        using var link = Process.Start(new ProcessStartInfo("cmd.exe",
            $"/d /c mklink /J \"{Folder}\" \"{outside.FullName}\"") { CreateNoWindow = true })!;
        link.WaitForExit();
        Assert.Equal(0, link.ExitCode);
        try
        {
            Assert.Throws<InvalidDataException>(() => Save(Game));
            Assert.Throws<InvalidDataException>(() => History());
            Assert.Throws<InvalidDataException>(() => Open(1));
            Assert.Empty(outside.GetFileSystemInfos());
        }
        finally { Directory.Delete(Folder); }
        Save(Game);
        Assert.True(CreateHardLinkW(Slot(2), Slot(1), IntPtr.Zero));
        Assert.Null(Open(2));
        Assert.Empty(History());
        Assert.Equal(3, Save(Game));
        Assert.Equal(3, Assert.Single(History()).Slot);
    }

    [Fact]
    public async Task ParallelAppendPreservesBothSlots()
    {
        var slots = await Task.WhenAll(Task.Run(() => Save(Game)), Task.Run(() => Save(Game)));
        Assert.Equal([1L, 2], slots.Order());
        Assert.Equal([2L, 1], History().Select(x => x.Slot));
        Assert.Empty(Directory.GetFiles(Folder, "*.tmp"));
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CreateHardLinkW(string path, string existing, IntPtr security);
}
