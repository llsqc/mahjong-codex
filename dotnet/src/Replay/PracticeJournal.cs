using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MahjongCodex.Domain;
using Microsoft.Win32.SafeHandles;

namespace MahjongCodex.Replay;

public sealed record PracticeDiscard(int Hand, long Seq, string Played, bool Drawn,
    string? Suggested, bool? SuggestedDrawn);
public sealed record PracticeGame(string Format, int Hands, PracticeDiscard[] Plays)
{
    public PracticeDetail[]? Details { get; init; }
    public PracticeRound[]? Rounds { get; init; }
    public PracticeOperation[]? Operations { get; init; }
    // Counts of the retained live prefixes. Both are null on ordinary archives.
    public int? LivePlays { get; init; }
    public int? LiveOperations { get; init; }
    public int Self { get; init; }
    public int Recoveries { get; init; }
}
public sealed record PracticeIndex(long Slot, string Format, int Hands, int Count);

/// <summary>Only the caller can establish that end_game was received. No events or raw logs are persisted.</summary>
public static partial class PracticeJournal
{
    private const string Folder = "practice-journal-v1";
    private const int MaxBytes = 1024 * 1024;
    private const long MaxSlot = 9999999999999999;
    private sealed record Entry<T>(int Version, long Slot, T Game);
    private static readonly JsonSerializerOptions Options = new()
    {
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        MaxDepth = 8
    };

    private static void Require(bool condition)
    {
        if (!condition) throw new InvalidDataException("invalid_practice_journal");
    }

    private static void Check(PracticeGame game, bool checkpoint = false)
    {
        if (game is not { Format: "east_only" or "hanchan", Hands: > 0 and <= 256, Plays.Length: <= 4096 })
            throw new InvalidDataException("invalid_practice_game");
        Require(game.Plays.Length > 0 || game.Operations is { Length: > 0 } ||
            checkpoint && game.Details is { Length: 0 } && game.Rounds != null && game.Operations == null);
        CheckOperations(game);
        long seq = 0;
        int hand = 1;
        foreach (var play in game.Plays)
        {
            if (play == null) throw new InvalidDataException("missing_discard");
            Require(play.Seq > seq && play.Hand >= hand && play.Hand <= game.Hands);
            Require((play.Suggested != null) == play.SuggestedDrawn.HasValue);
            try
            {
                _ = new Tile(play.Played);
                if (play.Suggested != null) _ = new Tile(play.Suggested);
            }
            catch (ContractException ex) { throw new InvalidDataException("invalid_practice_tile", ex); }
            seq = play.Seq;
            hand = play.Hand;
        }
    }

    private static string Name(long slot) => slot.ToString("D16", CultureInfo.InvariantCulture) + ".mcj";

    private static IEnumerable<long> Slots(string directory)
    {
        foreach (string path in Directory.EnumerateFileSystemEntries(directory))
        {
            string name = Path.GetFileName(path);
            if (name.Length == 20 && long.TryParse(name.AsSpan(0, 16), NumberStyles.None,
                CultureInfo.InvariantCulture, out long slot) && slot > 0 && name == Name(slot))
                yield return slot;
        }
    }

    public static long Save(string root, PracticeGame game) => Commit(root,game,false);

    // Rebuilt timelines are never live evidence. On a concurrent slot collision rescan before retrying.
    public static long SaveRebuilt(string root, PracticeGame game) =>
        Commit(Path.Combine(root,"practice-rebuilt"),game,true);

    private static long Commit(string root, PracticeGame game, bool rebuilt)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (game.Plays is not { Length: <= 4096 }) throw new InvalidDataException("invalid_plays");
        game = Snapshot(game);
        Check(game);
        using var pins = new DirectoryPins();
        string folder = pins.Open(root, create: true)!;
        for (int retry = 0; ; retry++)
        {
            var slots = Slots(folder).ToArray();
            if (rebuilt)
            {
                var expected = Encode(game, 1);
                foreach (long old in slots)
                    if (Read(folder, old) is { } saved && Encode(saved, 1).AsSpan().SequenceEqual(expected))
                        return old;
            }
            long slot = slots.DefaultIfEmpty().Max() + 1;
            Require(slot <= MaxSlot);
            string path = Path.Combine(folder, Name(slot));
            string temp = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");
            byte[] body = Encode(game, slot);
            Require(body.Length + SHA256.HashSizeInBytes <= (game.Details == null ? MaxBytes : MaxV2Bytes));
            var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                using (stream)
                {
                    stream.Write(body);
                    stream.Write(SHA256.HashData(body));
                    stream.Flush(flushToDisk: true);
                }
                // A competing writer may have committed this slot while we were flushing.
                try { File.Move(temp, path); return slot; }
                catch (IOException) when (retry < 8 && File.Exists(path)) { }
            }
            finally { File.Delete(temp); }
        }
    }

    public static IReadOnlyList<PracticeIndex> History(string root)
    {
        using var pins = new DirectoryPins();
        string? folder = pins.Open(root, create: false);
        if (folder == null) return [];
        List<PracticeIndex> result = [];
        foreach (long slot in Slots(folder).OrderDescending())
            if (Read(folder, slot) is { } game)
                result.Add(new(slot, game.Format, game.Hands, game.Plays.Length));
        return result;
    }

    public static PracticeGame? Open(string root, long slot)
    {
        if (slot is <= 0 or > MaxSlot) return null;
        using var pins = new DirectoryPins();
        string? folder = pins.Open(root, create: false);
        return folder == null ? null : Read(folder, slot);
    }

    private static PracticeGame? Read(string folder, long slot)
    {
        try
        {
            using var file = CheckedHandle(Path.Combine(folder, Name(slot)), directory: false);
            long length = RandomAccess.GetLength(file);
            Require(length > SHA256.HashSizeInBytes && length <= MaxV2Bytes);
            using var stream = new FileStream(file, FileAccess.Read);
            var bytes = new byte[length];
            stream.ReadExactly(bytes);
            var body = bytes.AsSpan(0, bytes.Length - SHA256.HashSizeInBytes);
            Require(SHA256.HashData(body).AsSpan().SequenceEqual(bytes.AsSpan(body.Length)));
            var game = Decode(body, slot);
            Check(game);
            return game;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Keep every parent open without delete sharing. Reject links before creating any child.
    private sealed class DirectoryPins : IDisposable
    {
        private readonly List<SafeFileHandle> handles = [];

        public string? Open(string root, bool create, string folder = Folder)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(root);
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
            Require(!root.Split('/', '\\').Contains("..") && !root.Replace('/', '\\').StartsWith(@"\\", StringComparison.Ordinal));
            var directory = new DirectoryInfo(Path.Combine(Path.GetFullPath(root), folder));
            Require(directory.FullName[1] == ':' && !directory.FullName.AsSpan(2).Contains(':') &&
                new DriveInfo(directory.Root.FullName).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Ram);
            var chain = new Stack<DirectoryInfo>();
            for (var part = directory; part != null; part = part.Parent) chain.Push(part);
            foreach (var part in chain)
            {
                if (!part.Exists)
                {
                    Require(!File.Exists(part.FullName) && part.LinkTarget == null);
                    if (!create) return null;
                    part.Create();
                }
                handles.Add(CheckedHandle(part.FullName, directory: true));
            }
            return directory.FullName;
        }

        public void Dispose()
        {
            foreach (var handle in handles) handle.Dispose();
        }
    }

    private static SafeFileHandle CheckedHandle(string path, bool directory, bool allowReplace = false)
    {
        const uint OpenReparsePoint = 0x00200000, BackupSemantics = 0x02000000, GenericRead = 0x80000000;
        var handle = CreateFileW(path, directory ? 0 : GenericRead,
            directory ? FileShare.ReadWrite : allowReplace ? FileShare.Read | FileShare.Delete : FileShare.Read,
            IntPtr.Zero, 3,
            OpenReparsePoint | (directory ? BackupSemantics : 0), IntPtr.Zero);
        try
        {
            if (handle.IsInvalid) throw new IOException("journal_open_failed");
            var attributes = File.GetAttributes(handle);
            Require((attributes & (FileAttributes.Device | FileAttributes.ReparsePoint)) == 0 &&
                attributes.HasFlag(FileAttributes.Directory) == directory);
            if (!directory)
                Require(GetFileInformationByHandleEx(handle, 1, out var info, 24) && info.Links == 1);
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
