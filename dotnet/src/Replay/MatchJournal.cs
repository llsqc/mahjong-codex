using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32.SafeHandles;

namespace MahjongCodex.Replay;

/// <summary>Append-only references to completed matches in the immutable demo-v1 library.</summary>
public static partial class MatchJournal
{
    private const string Folder = "match-journal-v1";
    private sealed record Entry(string MatchId, string Format, int EventCount, long[] Sequences, int[] Scores);
    private static readonly JsonSerializerOptions Options = new()
    {
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    private static void Require(bool valid)
    {
        if (!valid) throw new InvalidDataException("invalid_match_journal");
    }

    // Structural bounds only. The caller compares the complete tuple with the SHA-checked replay.
    private static void Check(Entry entry)
    {
        int id = 0;
        Require(entry.MatchId is { Length: 7 } && entry.MatchId.StartsWith("demo-", StringComparison.Ordinal)
            && int.TryParse(entry.MatchId.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && id is >= 1 and <= 20);
        Require(entry.Format == (id <= 5 || (id > 10 && id % 2 == 1) ? "east_only" : "hanchan"));
        Require(entry.EventCount is > 2 and <= 10000 && entry.Sequences.Length > 0);
        long previous = 1; // start_game and end_game are never decisions
        foreach (long sequence in entry.Sequences)
        {
            Require(sequence > previous && sequence < entry.EventCount);
            previous = sequence;
        }
        Require(entry.Scores.Length == 4 && entry.Scores.All(s => s is >= 0 and <= 100000 && s % 100 == 0)
            && entry.Scores.Sum() == 100000);
    }

    public static void Save(string root, string matchId, string format, int eventCount,
        IReadOnlyList<long> sequences, IReadOnlyList<int> scores)
    {
        ArgumentNullException.ThrowIfNull(sequences);
        ArgumentNullException.ThrowIfNull(scores);
        Require(sequences.Count is > 0 and < 10000 && scores.Count == 4);
        var entry = new Entry(matchId, format, eventCount, sequences.ToArray(), scores.ToArray());
        Check(entry);

        using var pins = new DirectoryPins();
        var directory = pins.Open(root, create: true)!;
        string temp = Path.Combine(directory.FullName, $"{Guid.NewGuid():N}.tmp");
        var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                JsonSerializer.Serialize(output, entry, Options);
                output.Flush(flushToDisk: true);
            }
            // A concurrent writer can win the same slot. Never replace its committed record.
            for (int retry = 0; ; retry++)
            {
                long next = Latest(directory) + 1;
                Require(next <= 9999999999999999);
                string target = Path.Combine(directory.FullName, Name(next));
                try { File.Move(temp, target); break; }
                catch (IOException) when (retry < 8 && File.Exists(target)) { }
            }
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>No entry or rejected reference returns null. Never silently substitute an older game.</summary>
    public static string? Load(string root, Func<string, string, int, IReadOnlyList<long>, IReadOnlyList<int>, bool> validate)
    {
        ArgumentNullException.ThrowIfNull(validate);
        Entry entry;
        using (var pins = new DirectoryPins())
        {
            var directory = pins.Open(root, create: false);
            if (directory is null) return null;
            long latest = Latest(directory);
            if (latest == 0) return null;
            entry = Read(directory, latest);
        }
        return Accepted(entry, validate) ? entry.MatchId : null;
    }

    private const int MaxBytes = 65536;

    private static Entry Read(DirectoryInfo directory, long slot)
    {
        string path = Path.Combine(directory.FullName, Name(slot));
        if (!OperatingSystem.IsWindows())
            Require(!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint));
        using var file = OperatingSystem.IsWindows() ? OpenLocal(path, directory: false)
            : File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        long size = RandomAccess.GetLength(file);
        Require(size is > 0 and <= MaxBytes);
        using var input = new FileStream(file, FileAccess.Read);
        var bytes = new byte[size];
        input.ReadExactly(bytes);
        return Decode(bytes);
    }

    private static Entry Decode(ReadOnlySpan<byte> bytes)
    {
        try
        {
            var entry = JsonSerializer.Deserialize<Entry>(bytes, Options)
                ?? throw new InvalidDataException("empty_match_journal");
            Check(entry);
            return entry;
        }
        catch (JsonException ex) { throw new InvalidDataException("invalid_match_journal", ex); }
    }

    private static string Name(long n) => n.ToString("D16", CultureInfo.InvariantCulture) + ".json";

    private static bool TrySlot(string name, out long number)
    {
        number = 0;
        return name.Length == 21 && long.TryParse(name.AsSpan(0, 16), NumberStyles.None,
            CultureInfo.InvariantCulture, out number) && number > 0 && name == Name(number);
    }

    private static long Latest(DirectoryInfo directory)
    {
        long latest = 0;
        foreach (var item in directory.EnumerateFileSystemInfos())
        {
            Require((item.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) == 0);
            if (item.Name.EndsWith(".tmp", StringComparison.Ordinal) &&
                Guid.TryParseExact(item.Name.AsSpan(0, item.Name.Length - 4), "N", out _)) continue;
            Require(TrySlot(item.Name, out long number));
            latest = Math.Max(latest, number);
        }
        return latest;
    }

    // Pin every existing component before creating or reading its child on the Windows delivery target.
    private sealed class DirectoryPins : IDisposable
    {
        private readonly List<SafeFileHandle> handles = [];

        public DirectoryInfo? Open(string root, bool create)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(root);
            Require(!root.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains(".."));
            var directory = new DirectoryInfo(Path.Combine(Path.GetFullPath(root), Folder));
            if (OperatingSystem.IsWindows())
                Require(directory.FullName[1] == ':' && new DriveInfo(directory.Root.FullName).DriveType
                    is DriveType.Fixed or DriveType.Removable or DriveType.Ram);

            var chain = new Stack<DirectoryInfo>();
            for (var part = directory; part != null; part = part.Parent) chain.Push(part);
            foreach (var part in chain)
            {
                if (!part.Exists)
                {
                    if (File.Exists(part.FullName) || part.LinkTarget != null) throw new InvalidDataException("journal_link");
                    if (!create) return null;
                    part.Create();
                    part.Refresh();
                }
                Require(!part.Attributes.HasFlag(FileAttributes.ReparsePoint));
                if (OperatingSystem.IsWindows()) handles.Add(OpenLocal(part.FullName, directory: true));
            }
            return directory;
        }

        public void Dispose()
        {
            foreach (var handle in handles) handle.Dispose();
        }
    }

    private static SafeFileHandle OpenLocal(string path, bool directory)
    {
        const uint OpenReparsePoint = 0x00200000, BackupSemantics = 0x02000000, GenericRead = 0x80000000;
        var handle = CreateFileW(path, directory ? 0 : GenericRead, directory ? FileShare.ReadWrite : FileShare.Read,
            IntPtr.Zero, 3, OpenReparsePoint | (directory ? BackupSemantics : 0), IntPtr.Zero);
        try
        {
            if (handle.IsInvalid) throw new IOException("journal_open_failed");
            var attributes = File.GetAttributes(handle);
            Require((attributes & (FileAttributes.Device | FileAttributes.ReparsePoint)) == 0 &&
                attributes.HasFlag(FileAttributes.Directory) == directory);
            if (!directory)
            {
                // FILE_STANDARD_INFO.NumberOfLinks follows the two LARGE_INTEGER fields.
                Require(GetFileInformationByHandleEx(handle, 1, out var info, 24) && info.Links == 1);
            }
            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct StandardInfo
    {
        [FieldOffset(16)] public uint Links;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share, IntPtr security,
        uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int kind, out StandardInfo info, int size);
}
