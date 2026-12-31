using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace MahjongCodex.Replay.Tests;

public sealed class JournalHistoryTests : IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,
        "../../../../../../scratch", $"task402-{Guid.NewGuid():N}")).FullName;
    private string Folder => Path.Combine(root, "match-journal-v1");
    private string Other => Path.Combine(root, "other");
    private string Slot(int n) => Path.Combine(Folder, $"{n:D16}.json");
    private const string V1 = """{"MatchId":"demo-01","Format":"east_only","EventCount":480,"Sequences":[3,11],"Scores":[21500,20000,37900,20600]}""";
    private static bool Valid(string id, string format, int count, IReadOnlyList<long> seq, IReadOnlyList<int> scores) =>
        seq.SequenceEqual([3L, 11]) && (id, format, count) switch
        {
            ("demo-01", "east_only", 480) => scores.SequenceEqual([21500, 20000, 37900, 20600]),
            ("demo-20", "hanchan", 830) => scores.SequenceEqual([49000, 26100, 18200, 6700]),
            _ => false
        };

    public void Dispose() => Directory.Delete(root, true);

    private void Seed()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Slot(1), V1);
        MatchJournal.Save(root, "demo-20", "hanchan", 830, [3, 11], [49000, 26100, 18200, 6700]);
    }

    [Fact]
    public void FiltersLegacyAndNewWithoutRenumbering()
    {
        Assert.Empty(MatchJournal.History(root, Valid));
        Assert.Null(MatchJournal.Open(root, 1, Valid));
        Assert.False(Directory.Exists(Folder));
        Seed();
        File.WriteAllText(Slot(7), V1);
        File.WriteAllText(Path.Combine(Folder, $"{Guid.NewGuid():N}.tmp"), "{");
        Assert.Equal([7L, 2, 1], MatchJournal.History(root, Valid).Select(x => x.Slot));
        Assert.Equal([7L, 1], MatchJournal.History(root, Valid, "east_only").Select(x => x.Slot));
        Assert.Equal(new JournalItem(2, "demo-20", "hanchan"), Assert.Single(MatchJournal.History(root, Valid, "hanchan")));
        Assert.Equal("demo-01", MatchJournal.Open(root, 1, Valid));
        Assert.Equal("demo-20", MatchJournal.Open(root, 2, Valid));
        Assert.Equal("demo-01", MatchJournal.Load(root, Valid));
        foreach (long n in new long[] { -1, 0, 3, long.MaxValue })
        {
            Assert.Null(MatchJournal.Open(root, n, Valid));
            Assert.Throws<InvalidDataException>(() => MatchJournal.Export(root, n, Valid));
        }
    }

    [Fact]
    public void IsolatesBadSlotsAndKeepsLatestSemantics()
    {
        Seed();
        File.WriteAllText(Slot(3), V1.Replace("[3,11]", "[3,12]"));
        Assert.Null(MatchJournal.Load(root, Valid));
        Assert.Null(MatchJournal.Open(root, 3, Valid));
        Assert.Equal([2L, 1], MatchJournal.History(root, Valid).Select(x => x.Slot));
        File.WriteAllText(Slot(3), "{");
        File.WriteAllText(Slot(1), V1.PadRight(65537));
        Assert.Equal(2, Assert.Single(MatchJournal.History(root, Valid)).Slot);
        Assert.Null(MatchJournal.Open(root, 3, Valid));
        Assert.Throws<InvalidDataException>(() => MatchJournal.Load(root, Valid));
        Assert.Throws<InvalidDataException>(() => MatchJournal.Export(root, 1, Valid));
        Assert.Equal("demo-20", MatchJournal.Open(root, 2, Valid));
        Assert.Throws<IOException>(() => MatchJournal.History(root, (_, _, _, _, _) => throw new IOException()));
    }

    [Fact]
    public void ExchangesOneValidatedSlotAcrossRootsAndAppendsOnly()
    {
        Seed();
        byte[] data = MatchJournal.Export(root, 1, Valid);
        Assert.Equal("demo-01", MatchJournal.Import(Other, data, Valid));
        Assert.Equal("demo-01", MatchJournal.Import(Other, data, (_, _, _, seq, scores) =>
        {
            Assert.Throws<NotSupportedException>(() => ((IList<long>)seq)[0] = 4);
            Assert.Throws<NotSupportedException>(() => ((IList<int>)scores)[0] = 100);
            Array.Clear(data);
            return true;
        }));
        Assert.Equal([2L, 1], MatchJournal.History(Other, Valid).Select(x => x.Slot));
        Assert.Equal(MatchJournal.Export(root, 1, Valid), MatchJournal.Export(Other, 2, Valid));
        Assert.Equal(V1, File.ReadAllText(Slot(1)));
        Assert.Equal("demo-20", MatchJournal.Load(root, Valid));
    }

    private static byte[] Envelope(string body, int version = 1)
    {
        byte[] bytes = Encoding.UTF8.GetBytes($"MCJ/{version}\n{body}");
        return [.. bytes, .. SHA256.HashData(bytes)];
    }

    [Fact]
    public void InvalidEnvelopeOrReferenceCannotCreateRecords()
    {
        Seed();
        var good = MatchJournal.Export(root, 1, Valid);
        var corrupt = good.ToArray();
        corrupt[10] ^= 1;
        foreach (byte[] data in new byte[][] { [], good[..^1], [.. good, 0], new byte[65537], corrupt,
            Envelope(V1, 2), Envelope(V1.Replace("[3,11]", "[3,3]")),
            Envelope(V1.Replace("[3,11]", "[3,12]")), Envelope("{\"Slot\":1," + V1[1..]),
            Envelope("{\"MatchId\":\"demo-01\"," + V1[1..]), Envelope(V1 + V1) })
            Assert.Throws<InvalidDataException>(() => MatchJournal.Import(Other, data, Valid));
        Assert.Throws<InvalidDataException>(() => MatchJournal.Import(Other, good, (_, _, _, _, _) => false));
        Assert.Throws<InvalidDataException>(() => MatchJournal.Export(root, 2, (_, _, _, _, _) => false));
        Assert.False(Directory.Exists(Other));
    }

    [Fact]
    public void RejectsTraversalAndIsolatesLinkedSlot()
    {
        Seed();
        var parent = Path.Combine(root, "nested", "..");
        Assert.Throws<InvalidDataException>(() => MatchJournal.History(parent, Valid));
        Assert.Throws<InvalidDataException>(() => MatchJournal.Open(parent, 1, Valid));
        Assert.Throws<InvalidDataException>(() => MatchJournal.Import(parent, MatchJournal.Export(root, 1, Valid), Valid));
        if (OperatingSystem.IsWindows()) Assert.True(CreateHardLinkW(Slot(3), Slot(1), IntPtr.Zero));
        else File.CreateSymbolicLink(Slot(3), Slot(1));
        Assert.Null(MatchJournal.Open(root, 3, Valid));
        Assert.Throws<InvalidDataException>(() => MatchJournal.Export(root, 3, Valid));
        Assert.Equal(2, MatchJournal.History(root, Valid)[0].Slot);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CreateHardLinkW(string path, string existing, IntPtr security);
}
