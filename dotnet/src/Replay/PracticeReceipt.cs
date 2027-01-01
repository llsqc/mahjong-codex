using System.Buffers.Binary;

namespace MahjongCodex.Replay;

public static partial class PracticeJournal
{
    // Re-import after cleanup must not create a second, purely offline slot.
    public static long? FindRecovery(string root, Guid id, PracticeGame rebuilt)
    {
        using var pins = new DirectoryPins();
        if (pins.Open(root, false) is not string folder) return null;
        string path = Path.Combine(folder, $"{id:N}.recovered");
        if (!File.Exists(path)) return null;
        using var handle = CheckedHandle(path, directory:false);
        Span<byte> bytes = stackalloc byte[40];
        Require(RandomAccess.GetLength(handle) == bytes.Length);
        using var input = new FileStream(handle, FileAccess.Read);
        input.ReadExactly(bytes);
        long slot = BinaryPrimitives.ReadInt64LittleEndian(bytes);
        Require(slot is > 0 and <= MaxSlot);
        var archived = Read(folder,slot) ?? throw new InvalidDataException("missing_recovery");
        Require(archived.LivePlays != null && bytes.SequenceEqual(Receipt(id,slot,Encode(archived,slot))));
        Require(archived.Hands == rebuilt.Hands && archived.Plays.Length == rebuilt.Plays.Length &&
            archived.Operations?.Length == rebuilt.Operations?.Length);
        Merge(archived,Snapshot(rebuilt));
        return slot;
    }
}
