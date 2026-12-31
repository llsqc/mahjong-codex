using MahjongCodex.Domain.Validation;
using static Local;

record EventRow(long Seq, long Millis, string[] Events);
record Performance(long Seq, long Millis, int LatencyMs);
record Summary(long Frames, int Keys, int Faults, long DurationMs, double AverageLatencyMs, int MaxLatencyMs);

static class Session
{
    public static string Image(long seq) => $"{seq:D12}.png";

    public static void Inspect(string directory, bool output = true)
    {
        var root = DirectoryPath(directory);
        if (File.Exists(Path.Combine(root, "attempts.jsonl")))
        {
            CalibrationAudit.Inspect(root);
            return;
        }
        Inventory(root, ["recognition.jsonl", "events.jsonl", "performance.jsonl", "summary.json", "keyframes", "clips"]);
        var frames = Rows<Sample>(Path.Combine(root, "recognition.jsonl"));
        var events = Rows<EventRow>(Path.Combine(root, "events.jsonl"));
        var performance = Rows<Performance>(Path.Combine(root, "performance.jsonl"));
        var report = Parse<Summary>(Text(Path.Combine(root, "summary.json")));
        Require(frames.Length > 0 && frames.Length == events.Length && events.Length == performance.Length, "frames");
        var keys = new HashSet<long>();
        int faults = 0;
        Sample? last = null;
        for (int i = 0; i < frames.Length; i++)
        {
            var f = frames[i];
            Rules.Validate(f);
            Require(last == null || f.Seq > last.Seq && f.Millis >= last.Millis, "order");
            Require(performance[i] == new Performance(f.Seq, f.Millis, f.LatencyMs), "performance");
            Require(events[i].Seq == f.Seq && events[i].Millis == f.Millis &&
                events[i].Events.SequenceEqual(Rules.Changes(last, f)), "events");
            if (f.Observation.Table && (keys.Count == 0 || events[i].Events.Length != 0)) keys.Add(f.Seq);
            if (f.Observation.Issues.Length != 0) faults++;
            last = f;
        }
        var latency = frames.Select(f => f.LatencyMs).Order().ToArray();
        var computed = new Summary(frames.Length, keys.Count, faults, frames[^1].Millis - frames[0].Millis,
            latency.Average(), latency[^1]);
        Require(computed == report, "summary");
        var keyDir = DirectoryPath(Path.Combine(root, "keyframes"));
        var clipDir = DirectoryPath(Path.Combine(root, "clips"));
        Inventory(keyDir, keys.Select(Image));
        var clips = ClipFrames(frames);
        Inventory(clipDir, clips.Select(Image));
        foreach (long seq in keys.Union(clips))
        {
            byte[]? key = keys.Contains(seq) ? Read(Path.Combine(keyDir, Image(seq)), 4 << 20) : null;
            byte[]? clip = clips.Contains(seq) ? Read(Path.Combine(clipDir, Image(seq)), 4 << 20) : null;
            Require(key == null || clip == null || key.SequenceEqual(clip), "frame_mismatch");
            Png.Check(key ?? clip!);
        }
        if (output)
        {
            long tables = frames.Count(f => f.Observation.Table);
            long ends = frames.Count(f => f.Observation.End);
            int p95 = latency[(latency.Length * 95 - 1) / 100];
            Console.WriteLine(FormattableString.Invariant(
                $"PASS frames={frames.Length} table={tables} end={ends} keys={keys.Count} faults={faults} clips={clips.Count} duration_ms={report.DurationMs} avg_ms={report.AverageLatencyMs:F3} max_ms={latency[^1]} p95_ms={p95}"));
        }
    }

    // This profile requires a safe image on every confirmed table frame.
    // A size-limited producer can trim older history; an unverifiable gap fails closed.
    internal static HashSet<long> ClipFrames(Sample[] frames, bool calibration = false)
    {
        var clips = new HashSet<long>();
        var before = new Queue<Sample>();
        long? fault = null;
        foreach (var f in frames)
        {
            while (before.TryPeek(out var head) && f.Millis - head.Millis > 2000) before.Dequeue();
            if (calibration ? !f.Observation.Table : f.Observation.Issues.Length > 0)
            {
                fault = f.Millis;
                foreach (var b in before) clips.Add(b.Seq);
            }
            if (!f.Observation.Table) continue;
            if (fault is long t && f.Millis - t <= 2000) clips.Add(f.Seq);
            before.Enqueue(f);
            if (before.Count > 128) before.Dequeue();
        }
        return clips;
    }
}
