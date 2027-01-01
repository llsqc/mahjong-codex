using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebStream;

// A finite, explicitly selected practice file. Never exposes a live tail, path or unprojected fields.
public static class PracticeArchive
{
    public sealed record Item(long Line, RowKind Kind, JsonElement Data, Guid GameKey = default);
    public static IEnumerable<Item> Read(string path, CancellationToken token)
    {
        var source = SessionFile.SelectPractice(path);
        using var file = source.Open(out var identity);
        long size = file.Length;
        if (size is <= 0 or > 512L * 1024 * 1024) throw new InvalidDataException("archive_size");
        using var input = new BufferedStream(file, 65536);
        byte[] line = new byte[65536];
        int? seat = null;
        int used = 0;
        long number = 1;
        for (long offset = 0; offset < size; offset++)
        {
            if ((offset & 65535) == 0) token.ThrowIfCancellationRequested();
            int b = input.ReadByte();
            if (b < 0) throw new EndOfStreamException();
            if (b != 10)
            {
                if (used == line.Length) throw new InvalidDataException("oversize");
                line[used++] = (byte)b;
                continue;
            }
            long n = number++;
            long start = offset - used;
            var item = Projection.Parse(line.AsMemory(0,used),ref seat);
            used = 0;
            if (item is not { } row) continue;
            if (row.Kind == RowKind.MjaiEvent && row.Data.GetProperty("event").GetProperty("type").GetString() == "end_game")
            {
                using var check = source.Open(out var id);
                if (identity != id || check.Length < size) throw new IOException("stale");
            }
            Guid key = row.Kind == RowKind.MjaiEvent && row.Data.GetProperty("event").GetProperty("type").GetString()=="start_game"
                ? source.GameKey(start,row.Data) : Guid.Empty;
            yield return new(n,row.Kind,row.Data,key);
        }
    }
}
