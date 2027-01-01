using System.Security.Cryptography;
using System.Text.Json;

namespace MahjongCodex.Replay;

public static partial class PracticeJournal
{
    private const string CheckpointFolder = "practice-checkpoints-v1";
    private const int HeaderSize = 4 + 16;
    private static ReadOnlySpan<byte> CheckpointMagic => "MCP1"u8;
    private static string CheckpointName(Guid id) => $"{id:N}.mcp";

    // Slot zero is reserved for unfinished records. Bind the content to the session,
    // without retaining any source metadata or filesystem paths.
    public static void SaveCheckpoint(string root, Guid id, PracticeGame game)
    {
        Require(id != Guid.Empty);
        ArgumentNullException.ThrowIfNull(game);
        Require(game.Plays is { Length: <= 4096 });
        game = Snapshot(game);
        Check(game, checkpoint: true);
        byte[] body = Encode(game, 0);
        Require(body.Length + SHA256.HashSizeInBytes <= (game.Details == null ? MaxBytes : MaxV2Bytes));
        byte[] data = new byte[HeaderSize + body.Length + SHA256.HashSizeInBytes];
        CheckpointMagic.CopyTo(data);
        id.TryWriteBytes(data.AsSpan(4, 16));
        body.CopyTo(data, HeaderSize);
        int end = HeaderSize + body.Length;
        SHA256.HashData(data.AsSpan(0, end), data.AsSpan(end));

        using var pins = new DirectoryPins();
        var folder = pins.Open(root, create: true, CheckpointFolder)!;
        using var lease = LockCheckpoint(folder, id);
        var target = Path.Combine(folder, CheckpointName(id));
        var temp = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");
        var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                output.Write(data);
                output.Flush(flushToDisk: true);
            }
            CheckExisting(target);
            // Same-directory rename replaces the previous checkpoint without a delete gap.
            File.Move(temp, target, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    // A corrupt regular file may be superseded or cleared, never a link or directory.
    private static void CheckExisting(string path)
    {
        try { _ = File.GetAttributes(path); }
        catch (FileNotFoundException) { return; }
        using var file = CheckedHandle(path, directory: false, allowReplace: true);
    }

    public static void ClearCheckpoint(string root, Guid id)
    {
        Require(id != Guid.Empty);
        using var pins = new DirectoryPins();
        var folder = pins.Open(root, create: false, CheckpointFolder);
        if (folder == null) return;
        using var lease = LockCheckpoint(folder, id);
        ClearFile(folder, id);
    }

    private static void ClearFile(string folder, Guid id)
    {
        var path = Path.Combine(folder, CheckpointName(id));
        CheckExisting(path);
        File.Delete(path);
    }

    public static PracticeGame? OpenCheckpoint(string root, Guid id)
    {
        Require(id != Guid.Empty);
        using var pins = new DirectoryPins();
        var folder = pins.Open(root, create: false, CheckpointFolder);
        return folder == null ? null : ReadCheckpoint(folder, id);
    }

    public static IReadOnlyList<Guid> Checkpoints(string root)
    {
        using var pins = new DirectoryPins();
        var folder = pins.Open(root, create: false, CheckpointFolder);
        if (folder == null) return [];
        List<Guid> result = [];
        foreach (var path in Directory.EnumerateFiles(folder, "*.mcp"))
        {
            var name = Path.GetFileName(path);
            if (name.Length == 36 && Guid.TryParseExact(name.AsSpan(0, 32), "N", out var id) &&
                id != Guid.Empty && name == CheckpointName(id) && ReadCheckpoint(folder, id) != null)
                result.Add(id);
        }
        result.Sort();
        return result;
    }

    private static PracticeGame? ReadCheckpoint(string folder, Guid id)
    {
        try
        {
            // Share delete so a simultaneous rename leaves this reader on the old complete file.
            using var file = CheckedHandle(Path.Combine(folder, CheckpointName(id)), directory: false, allowReplace: true);
            long size = RandomAccess.GetLength(file);
            Require(size > HeaderSize + SHA256.HashSizeInBytes && size <= HeaderSize + MaxV2Bytes);
            using var stream = new FileStream(file, FileAccess.Read);
            byte[] data = new byte[size];
            stream.ReadExactly(data);
            var content = data.AsSpan(0, data.Length - SHA256.HashSizeInBytes);
            Require(content.StartsWith(CheckpointMagic) && new Guid(content.Slice(4, 16)) == id &&
                SHA256.HashData(content).AsSpan().SequenceEqual(data.AsSpan(content.Length)));
            var game = Decode(content[HeaderSize..], 0);
            Check(game, checkpoint: true);
            return game;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
