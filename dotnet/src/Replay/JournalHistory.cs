using System.Security.Cryptography;
using System.Text.Json;
using Validator = System.Func<string, string, int, System.Collections.Generic.IReadOnlyList<long>,
    System.Collections.Generic.IReadOnlyList<int>, bool>;

namespace MahjongCodex.Replay;

public sealed record JournalItem(long Slot, string MatchId, string Format);

public static partial class MatchJournal
{
    // Keep the arrays to be exported or saved private, even during a successful callback.
    private static bool Accepted(Entry entry, Validator validate) =>
        validate(entry.MatchId, entry.Format, entry.EventCount,
            Array.AsReadOnly(entry.Sequences.ToArray()), Array.AsReadOnly(entry.Scores.ToArray()));

    private static Entry? TryRead(DirectoryInfo directory, long slot)
    {
        // Isolate single-slot damage or removal. Root and callback errors must still propagate.
        try { return Read(directory, slot); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static IReadOnlyList<JournalItem> History(string root, Validator validate, string? format = null)
    {
        ArgumentNullException.ThrowIfNull(validate);
        Require(format is null or "east_only" or "hanchan");
        using var pins = new DirectoryPins();
        var directory = pins.Open(root, create: false);
        if (directory == null) return [];
        var slots = new List<long>();
        foreach (var file in directory.EnumerateFileSystemInfos())
            if (TrySlot(file.Name, out var slot)) slots.Add(slot);

        var result = new List<JournalItem>();
        foreach (long slot in slots.OrderDescending())
        {
            var entry = TryRead(directory, slot);
            if (entry != null && (format == null || entry.Format == format) && Accepted(entry, validate))
                result.Add(new JournalItem(slot, entry.MatchId, entry.Format));
        }
        return result;
    }

    private static Entry? Selected(string root, long slot, Validator validate)
    {
        ArgumentNullException.ThrowIfNull(validate);
        if (slot is <= 0 or > 9999999999999999) return null;
        Entry? entry;
        using (var pins = new DirectoryPins())
        {
            var directory = pins.Open(root, create: false);
            if (directory == null) return null;
            entry = TryRead(directory, slot);
        }
        return entry != null && Accepted(entry, validate) ? entry : null;
    }

    public static string? Open(string root, long slot, Validator validate) =>
        Selected(root, slot, validate)?.MatchId;

    // One portable record: fixed version header, UTF-8 Entry, SHA-256 of header and body.
    // The digest detects corruption. Only the frozen-library validator establishes trust.
    private static ReadOnlySpan<byte> Header => "MCJ/1\n"u8;

    public static byte[] Export(string root, long slot, Validator validate)
    {
        var entry = Selected(root, slot, validate) ?? throw new InvalidDataException("unavailable_slot");
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(entry, Options);
        int length = Header.Length + body.Length;
        Require(length + SHA256.HashSizeInBytes <= MaxBytes);
        var data = new byte[length + SHA256.HashSizeInBytes];
        Header.CopyTo(data);
        body.CopyTo(data, Header.Length);
        SHA256.HashData(data.AsSpan(0, length), data.AsSpan(length));
        return data;
    }

    public static string Import(string root, byte[] data, Validator validate)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(validate);
        Require(data.Length > Header.Length + SHA256.HashSizeInBytes && data.Length <= MaxBytes);
        ReadOnlySpan<byte> snapshot = (byte[])data.Clone();
        var content = snapshot[..^SHA256.HashSizeInBytes];
        Require(content.StartsWith(Header) &&
            SHA256.HashData(content).AsSpan().SequenceEqual(snapshot[^SHA256.HashSizeInBytes..]));
        var entry = Decode(content[Header.Length..]);
        Require(Accepted(entry, validate));
        Save(root, entry.MatchId, entry.Format, entry.EventCount, entry.Sequences, entry.Scores);
        return entry.MatchId;
    }
}
