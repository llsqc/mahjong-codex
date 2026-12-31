using System.Security.Cryptography;
using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebStream;

/// <summary>Serial gate for one Tail. Only Reset forgets evidence from the stream.</summary>
public sealed class Guard : ISyncGuard
{
    private enum Phase { Waiting, Game, Hand }
    private Phase phase;
    private long epoch, seq, generation = 1;
    private TimeSpan clock, seen;
    private bool live;
    private readonly Dictionary<string, long> records = new();

    public void Reset()
    {
        epoch = seq = 0;
        clock = seen = default;
        live = false;
        phase = Phase.Waiting;
        generation = 1;
        records.Clear();
    }

    public void Desync()
    {
        generation++;
        phase = Phase.Waiting;
    }

    private GuardResult Invalidate(string reason)
    {
        Desync();
        return new(GuardOperation.Reset, false, reason);
    }

    private static GuardResult Drop(string reason) => new(GuardOperation.Drop, false, reason);
    private static GuardResult Apply(string reason) => new(GuardOperation.Apply, false, reason);

    public GuardResult Feed(WebRow row, TimeSpan now)
    {
        bool clockOk = now >= clock;
        if (clockOk) clock = now;
        if (row.Epoch < 1 || row.Seq < 1) return Invalidate("invalid");
        if (!clockOk && (row.Epoch, row.Seq).CompareTo((epoch, seq)) <= 0) return Invalidate("clock");
        if (row.Epoch < epoch) return Drop("old_epoch");
        bool missingReset = row.Epoch > epoch && epoch != 0 && row.Kind != RowKind.Reset;
        if (row.Epoch > epoch)
        {
            epoch = row.Epoch;
            seq = 0;
            live = false;
        }
        if (row.Seq <= seq) return Drop("old_seq");
        bool gap = row.Seq != seq + 1;
        seq = row.Seq;
        if (!clockOk) return Invalidate("clock");
        if (gap || missingReset) return Invalidate("gap");
        if (row.Seen < seen || row.Seen > now) return Invalidate("invalid_time");
        seen = row.Seen;
        if (row.Kind == RowKind.Reset) return Invalidate("source_reset");
        if (live && !row.Live) return Invalidate("history_after_live");
        live = row.Live;

        string? name;
        string key;
        try { (name, key) = Identify(row); }
        catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or FormatException
            or JsonException or ArgumentException)
        {
            return Invalidate("invalid");
        }

        bool known = records.TryGetValue(key, out long previous);
        if (previous == generation) return Drop("duplicate");
        if (!known && records.Count >= 100_000) return Invalidate("capacity");
        if (phase == Phase.Waiting && name != "start_game")
        {
            // Observed but never applied. A later full prefix may still need this row.
            records.TryAdd(key, 0);
            return Drop("unsynced");
        }
        records[key] = generation;
        switch (name)
        {
            case "start_game":
                if (phase != Phase.Waiting) return Invalidate("unexpected_start");
                phase = Phase.Game;
                break;
            case "end_game":
                phase = Phase.Waiting;
                break;
            case "start_kyoku":
                if (phase != Phase.Game) return Invalidate("unexpected_hand");
                phase = Phase.Hand;
                break;
            case "end_kyoku":
                phase = Phase.Game;
                break;
            default:
                if (phase != Phase.Hand) return name is null ? Drop("no_hand") : Invalidate("missing_hand");
                if (!live) return Apply("history");
                if (known) return Apply("replay");
                if (now - seen >= TimeSpan.FromSeconds(5)) return Apply("expired");
                return new(GuardOperation.Apply, true, "live");
        }
        return Apply("boundary");
    }

    private static (string?, string) Identify(WebRow row)
    {
        var data = row.Data;
        string? name = null;
        var kind = data.GetProperty("kind").GetString();
        var stamp = data.GetProperty("ts_ms").GetInt64();
        if (stamp < 0) throw new FormatException();
        using var bytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            writer.WriteStartArray();
            writer.WriteStringValue(kind);
            writer.WriteNumberValue(stamp);
            if (row.Kind == RowKind.MjaiEvent && kind == "mjai_event")
            {
                var evt = data.GetProperty("event");
                name = evt.GetProperty("type").GetString();
                if (string.IsNullOrEmpty(name)) throw new FormatException();
                if (name == "start_game") Projection.Seat(evt.GetProperty("id"));
                WriteObject(writer, evt);
            }
            else if (row.Kind == RowKind.BotReaction && kind == "bot_reaction")
            {
                writer.WriteNumberValue(Projection.Seat(data.GetProperty("actor_id")));
                WriteObject(writer, data.GetProperty("trigger"));
                WriteObject(writer, data.GetProperty("action"));
            }
            else throw new FormatException();
            writer.WriteEndArray();
        }
        return (name, Convert.ToHexString(SHA256.HashData(bytes.GetBuffer().AsSpan(0, (int)bytes.Length))));
    }

    // Object order and reaction latency do not distinguish two otherwise identical records.
    private static void WriteObject(Utf8JsonWriter writer, JsonElement value)
    {
        writer.WriteStartObject();
        foreach (var field in value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            writer.WritePropertyName(field.Name);
            WriteValue(writer, field.Value);
        }
        writer.WriteEndObject();
    }

    private static void WriteValue(Utf8JsonWriter writer, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object) WriteObject(writer, value);
        else if (value.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in value.EnumerateArray()) WriteValue(writer, item);
            writer.WriteEndArray();
        }
        else value.WriteTo(writer);
    }
}
