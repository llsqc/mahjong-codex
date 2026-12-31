using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MahjongCodex.Domain.Validation;

namespace MahjongCodex.Replay;

/// <summary>One isolated session. Pass only newly rendered, sanitized PNGs from the validation host.</summary>
public sealed partial class ValidationJournal : IJournal
{
    private readonly object gate = new();
    private readonly Pins pins = new();
    private readonly FileStream recognition, events, performance;
    private readonly Queue<(long Seq, long Millis, byte[] Png)> before = new();
    private int bufferedBytes;
    private long clipUntil = -1;
    private CalibrationTrace? trace;
    public CalibrationTrace BeginCalibration()
    {
        lock (gate)
        {
            if (closed || frames != 0 || trace != null) throw new InvalidOperationException();
            return trace = new CalibrationTrace(New("attempts.jsonl"));
        }
    }
    private int tileMasks;
    public void AddTileMask(byte[] mask)
    {
        lock (gate)
        {
            Require(!closed && trace != null && tileMasks < 128 && mask.Length is > 24 and < 8192);
            CheckPng(mask);
            Require(System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(mask.AsSpan(16)) == 24 &&
                System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(mask.AsSpan(20)) == 32);
            if (tileMasks == 0) pins.Add(Path.Combine(SessionDirectory, "tiles"), create: true);
            using var stream = New(Path.Combine("tiles", $"tile-{tileMasks + 1:D3}.png"));
            stream.Write(mask);
            tileMasks++;
        }
    }

    private long firstMillis, totalLatency;
    private int frames, maxLatency;
    private Sample? previous;
    private bool closed;
    public string SessionDirectory { get; }
    public int Keys { get; private set; }
    public int Faults { get; private set; }

    public ValidationJournal(string root)
    {
        try
        {
            var parent = pins.Open(root, create: true);
            SessionDirectory = Path.Combine(parent, $"session-{Guid.NewGuid():N}");
            pins.Add(SessionDirectory, create: true);
            pins.Add(Path.Combine(SessionDirectory, "keyframes"), create: true);
            pins.Add(Path.Combine(SessionDirectory, "clips"), create: true);
            recognition = New("recognition.jsonl");
            events = New("events.jsonl");
            performance = New("performance.jsonl");
        }
        catch
        {
            Release();
            throw;
        }
    }

    private FileStream New(string name) => new(Path.Combine(SessionDirectory, name),
        FileMode.CreateNew, FileAccess.Write, FileShare.Read);

    private static void Line<T>(FileStream stream, T value)
    {
        JsonSerializer.Serialize(stream, value);
        stream.WriteByte((byte)'\n');
        stream.Flush();
    }

    public string[] Append(Sample sample, byte[]? safePng)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(closed, this);
            Check(sample, previous);
            // A caller may reuse its buffers after Append. Keep a private, validated snapshot.
            var current = sample with
            {
                Observation = sample.Observation with
                {
                    Issues = [.. sample.Observation.Issues],
                    Readings = sample.Observation.Readings.Select(r => r with { Values = [.. r.Values] }).ToArray()
                }
            };
            Check(current, previous);
            byte[]? png = null;
            if (current.Observation.Table && safePng != null)
            {
                Require(safePng.Length is > 0 and <= 4 * 1024 * 1024);
                png = (byte[])safePng.Clone();
                CheckPng(png);
            }
            var changes = Changes(previous?.Observation, current.Observation);
            bool fault = current.Observation.Issues.Length != 0;
            bool key = changes.Length != 0 || Keys == 0;
            if (trace != null)
            {
                (changes, key) = trace.Transition(current, png);
                fault = !current.Observation.Table;
            }
            try
            {
                SaveFrames(current, png, key, fault);
                Line(events, new { current.Seq, current.Millis, Events = changes });
                Line(performance, new { current.Seq, current.Millis, current.LatencyMs });
                // Recognition is the replay source. Only append after the other outputs succeeded.
                Line(recognition, current);
                if (frames++ == 0) firstMillis = current.Millis;
                if (fault) Faults++;
                totalLatency += current.LatencyMs;
                maxLatency = Math.Max(maxLatency, current.LatencyMs);
                previous = current;
                return changes;
            }
            catch
            {
                Release();
                throw;
            }
        }
    }

    private void Image(string folder, long seq, byte[] png)
    {
        using var stream = New(Path.Combine(folder, seq.ToString("D12", CultureInfo.InvariantCulture) + ".png"));
        stream.Write(png);
    }

    private void SaveFrames(Sample sample, byte[]? png, bool key, bool fault)
    {
        long now = sample.Millis;
        while (before.TryPeek(out var first) && now - first.Millis > 2000)
            bufferedBytes -= before.Dequeue().Png.Length;
        if (fault)
        {
            clipUntil = now + 2000;
            while (before.TryDequeue(out var frame)) Image("clips", frame.Seq, frame.Png);
            bufferedBytes = 0;
        }
        if (png == null) return;
        if (key)
        {
            Image("keyframes", sample.Seq, png);
            Keys++;
        }
        // Already written frames never re-enter the queue, including overlapping windows.
        if (now <= clipUntil) Image("clips", sample.Seq, png);
        else
        {
            before.Enqueue((sample.Seq, now, png));
            bufferedBytes += png.Length;
            while (before.Count > 128 || bufferedBytes > 32 * 1024 * 1024)
                bufferedBytes -= before.Dequeue().Png.Length;
        }
    }

    public void Finish()
    {
        lock (gate)
        {
            if (closed) return;
            try
            {
                using var summary = New("summary.json");
                if (trace != null)
                {
                    JsonSerializer.Serialize(summary, new
                    {
                        Version = 2, TileMasks = tileMasks, Frames = frames, Keys, Faults, DurationMs = (previous?.Millis ?? 0) - firstMillis,
                        AverageLatencyMs = frames == 0 ? 0 : (double)totalLatency / frames,
                        MaxLatencyMs = maxLatency, Calibration = trace.Summary()
                    });
                    return;
                }
                JsonSerializer.Serialize(summary, new
                {
                    Frames = frames, Keys, Faults, DurationMs = (previous?.Millis ?? 0) - firstMillis,
                    AverageLatencyMs = frames == 0 ? 0 : (double)totalLatency / frames,
                    MaxLatencyMs = maxLatency
                });
            }
            finally { Release(); }
        }
    }

    private void Release()
    {
        closed = true;
        before.Clear();
        previous = null;
        using var directories = pins;
        using var attempts = trace?.Stream;
        using var log = recognition;
        using var transitions = events;
        using var timings = performance;
    }

    public void Dispose() => Finish();

    private static readonly JsonSerializerOptions Strict = new()
    {
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    /// <summary>Validate the ordered stream, including unfinished sessions. Re-append with null PNG to recover events.</summary>
    public static IEnumerable<Sample> Replay(string sessionDirectory)
    {
        using var directories = new Pins();
        var path = directories.Open(sessionDirectory, create: false);
        using var stream = Pins.Read(Path.Combine(path, "recognition.jsonl"));
        var line = new byte[65536];
        int count = 0;
        Sample? last = null;
        for (int b; (b = stream.ReadByte()) >= 0;)
        {
            if (b != '\n')
            {
                Require(count < line.Length);
                line[count++] = (byte)b;
                continue;
            }
            Sample sample;
            try
            {
                sample = JsonSerializer.Deserialize<Sample>(line.AsSpan(0, count), Strict)
                    ?? throw new InvalidDataException("missing_sample");
            }
            catch (JsonException) { throw new InvalidDataException("bad_sample"); }
            Check(sample, last);
            last = sample;
            count = 0;
            yield return sample;
        }
        Require(count == 0);
    }
}
