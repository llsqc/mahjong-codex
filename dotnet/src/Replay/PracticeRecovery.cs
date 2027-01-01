using System.Buffers.Binary;
using System.Security.Cryptography;

namespace MahjongCodex.Replay;

public static partial class PracticeJournal
{
    // Serialize replacement, cleanup and recovery of this id across local processes.
    private static FileStream LockCheckpoint(string folder, Guid id) =>
        new(Path.Combine(folder, $"{id:N}.lock"), FileMode.CreateNew, FileAccess.Write,
            FileShare.None, 1, FileOptions.DeleteOnClose);

    /// <summary>Caller verifies same-source full replay and termination before calling.</summary>
    public static long SaveRecovered(string root, Guid id, PracticeGame rebuilt)
    {
        Require(id != Guid.Empty);
        ArgumentNullException.ThrowIfNull(rebuilt);
        Require(rebuilt.Plays is { Length: <= 4096 });
        var full = Snapshot(rebuilt);
        Check(full);
        using var pins = new DirectoryPins();
        string source = pins.Open(root, false, CheckpointFolder) ?? throw new InvalidDataException("no_checkpoint");
        using var lease = LockCheckpoint(source, id);
        var live = ReadCheckpoint(source, id) ?? throw new InvalidDataException("invalid_checkpoint");
        var game = Merge(live, full);
        string folder = pins.Open(root, true)!;
        long slot = PublishRecovery(folder, id, game);
        // Neither a failed verification nor a failed cleanup permits publishing a second slot.
        var restored = Read(folder, slot);
        Require(restored != null && Encode(restored, slot).AsSpan().SequenceEqual(Encode(game, slot)));
        ClearFile(source, id);
        return slot;
    }

    // Publish a slot reservation before the official record. On interrupted
    // cleanup or a restored checkpoint, the same id can only finish this exact write.
    private static long PublishRecovery(string folder, Guid id, PracticeGame game)
    {
        var receipt = Path.Combine(folder, $"{id:N}.recovered");
        if (File.Exists(receipt))
        {
            var bytes = new byte[40];
            using (var handle = CheckedHandle(receipt, directory: false))
            {
                Require(RandomAccess.GetLength(handle) == bytes.Length);
                using var input = new FileStream(handle, FileAccess.Read);
                input.ReadExactly(bytes);
            }
            long reserved = BinaryPrimitives.ReadInt64LittleEndian(bytes);
            Require(reserved is > 0 and <= MaxSlot);
            byte[] previous = Encode(game, reserved);
            Require(previous.Length + SHA256.HashSizeInBytes <= MaxV2Bytes &&
                bytes.AsSpan().SequenceEqual(Receipt(id, reserved, previous)));
            var path = Path.Combine(folder, Name(reserved));
            if (!File.Exists(path))
            {
                WriteNew(path, previous, SHA256.HashData(previous));
                return reserved;
            }
            // Only a verified ordinary archive can prove that a normal Save won the
            // no-overwrite race while this recovery was interrupted. Never discard
            // the reservation for an unreadable slot or another recovered record.
            var existing = Read(folder, reserved);
            if (existing is not { LivePlays: null }) return reserved;
            File.Delete(receipt);
        }

        for (int attempt = 0; ; attempt++)
        {
            long slot = Slots(folder).DefaultIfEmpty().Max() + 1;
            Require(slot <= MaxSlot);
            var path = Path.Combine(folder, Name(slot));
            byte[] body = Encode(game, slot);
            Require(body.Length + SHA256.HashSizeInBytes <= MaxV2Bytes);
            WriteNew(receipt, Receipt(id, slot, body), []);
            try
            {
                WriteNew(path, body, SHA256.HashData(body));
                return slot;
            }
            catch (IOException) when (attempt < 8 && File.Exists(path))
            {
                // Another id or an ordinary commit took the slot. Our no-overwrite rename failed.
                File.Delete(receipt);
            }
        }
    }

    private static byte[] Receipt(Guid id, long slot, byte[] body)
    {
        byte[] data = new byte[40];
        BinaryPrimitives.WriteInt64LittleEndian(data, slot);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(id.ToByteArray());
        hash.AppendData(body);
        hash.GetHashAndReset(data.AsSpan(8));
        return data;
    }

    private static void WriteNew(string path, byte[] data, byte[] digest)
    {
        var temp = Path.Combine(Path.GetDirectoryName(path)!, $"{Guid.NewGuid():N}.tmp");
        var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                output.Write(data);
                output.Write(digest);
                output.Flush(flushToDisk: true);
            }
            File.Move(temp, path);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }
}
