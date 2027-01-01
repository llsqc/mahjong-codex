using System.Buffers.Binary;
using MahjongCodex.Domain.Validation;
using static Local;

internal static class CalibrationAudit
{
    record Attempt([property: System.Text.Json.Serialization.JsonPropertyName("Attempt")] long AttemptId, long Millis, string Outcome, int Candidates, long? Seq, long? KeySeq);
    record Totals(long Attempts, int Located, int Uncalibrated, int Gaps, string StopReason, long ElapsedMs,
        Dictionary<string, int> Outcomes);
    record Report(int Version, int TileMasks, int Frames, int Keys, int Faults, long DurationMs,
        double AverageLatencyMs, int MaxLatencyMs, Totals Calibration);

    public static void Inspect(string root)
    {
        var report = Parse<Report>(Text(Path.Combine(root, "summary.json")));
        var counts = report.Calibration;
        Require(report.Version == 2 && report.TileMasks is >= 0 and <= 128 &&
            counts.StopReason is "Closed" or "Manual" or "Emergency" or "TimeLimit" or "Fault" or "Completed", "v2");
        List<string> names = ["recognition.jsonl","attempts.jsonl","events.jsonl","performance.jsonl",
            "summary.json","keyframes","clips"];
        if (report.TileMasks != 0)
        {
            names.Add("tiles");
            var tiles = DirectoryPath(Path.Combine(root, "tiles"));
            var files = Enumerable.Range(1, report.TileMasks).Select(n => $"tile-{n:D3}.png");
            Inventory(tiles, files);
            foreach (string name in files)
            {
                var png = Read(Path.Combine(tiles, name), 8192);
                Png.Check(png);
                Require(BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)) == 24 &&
                        BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) == 32, "tile_size");
            }
        }
        Inventory(root, names);
        var rows = Rows<Sample>(Path.Combine(root, "recognition.jsonl"));
        var events = Rows<EventRow>(Path.Combine(root, "events.jsonl"));
        var perf = Rows<Performance>(Path.Combine(root, "performance.jsonl"));
        var attempts = Rows<Attempt>(Path.Combine(root, "attempts.jsonl"));
        Require(rows.Length == report.Frames && rows.Length == events.Length &&
            rows.Length == perf.Length && attempts.Length == counts.Attempts, "lengths");
        var keys = new HashSet<long>();
        var clips = Session.ClipFrames(rows, true);
        var kd = DirectoryPath(Path.Combine(root, "keyframes"));
        var cd = DirectoryPath(Path.Combine(root, "clips"));
        Inventory(cd, clips.Select(Session.Image));
        int index = 0, gaps = 0;
        long reference = 0, latest = 0;
        byte[]? previous = null;
        bool gap = false;
        for (int i = 0; i < attempts.Length; i++)
        {
            var a = attempts[i];
            Require(a.AttemptId == i + 1 && a.Millis >= latest && a.Candidates >= 0 &&
                a.Outcome is "Located" or "Unstable" or "Missing" or "WindowUnavailable" or
                    "FrameRejected" or "Cancelled" or "Error", "attempt");
            latest = a.Millis;
            if (a.Seq == null)
            {
                Require(a.Outcome != "Located" && a.KeySeq == null, "missing_frame");
                continue;
            }
            var s = rows[index];
            Rules.Validate(s);
            Require(s.Seq == index + 1 && a.Seq == s.Seq && s.Millis == a.Millis &&
                perf[index] == new Performance(s.Seq, s.Millis, s.LatencyMs), "sequence");
            List<string> expected = [];
            if (!s.Observation.Table)
            {
                Require(!gap && a.KeySeq == null && a.Outcome != "Located" &&
                    s.Observation.Issues.SequenceEqual(["signal_lost"]) && s.Observation.Readings.Length == 0, "gap");
                gap = true;
                gaps++;
                expected.Add("定位中断");
            }
            else
            {
                Require(a.Outcome == "Located" && !s.Observation.End &&
                    s.Observation.Issues.SequenceEqual(["uncalibrated"]) &&
                    s.Observation.Readings.All(r => r.Values.Length == 0 && r.Confidence == 0), "unknown");
                if (gap) expected.Add("重新定位");
                gap = false;
                if (a.KeySeq == s.Seq)
                {
                    byte[] image = Read(Path.Combine(kd, Session.Image(s.Seq)), 4 << 20);
                    Png.Check(image);
                    Require(previous == null || !previous.SequenceEqual(image), "duplicate_key");
                    expected.Add(previous == null ? "首次定位" : "轮廓更新");
                    previous = image;
                    keys.Add(reference = s.Seq);
                }
                Require(reference > 0 && a.KeySeq == reference, "key_reference");
                if (clips.Contains(s.Seq))
                    Require(previous!.SequenceEqual(Read(Path.Combine(cd, Session.Image(s.Seq)), 4 << 20)), "clip");
            }
            Require(events[index].Seq == s.Seq && events[index].Millis == s.Millis &&
                expected.SequenceEqual(events[index].Events), "events");
            index++;
        }
        Inventory(kd, keys.Select(Session.Image));
        var outcomes = attempts.GroupBy(a => a.Outcome).ToDictionary(g => g.Key, g => g.Count());
        Require(index == rows.Length && counts.Gaps == gaps && report.Faults == gaps && keys.Count == report.Keys &&
            counts.Located == rows.Length - gaps && counts.Uncalibrated == counts.Located &&
            counts.Outcomes.Count == outcomes.Count && outcomes.All(p => counts.Outcomes.GetValueOrDefault(p.Key) == p.Value),
            "totals");
        var times = rows.Select(s => s.LatencyMs).DefaultIfEmpty().ToArray();
        Require(report.AverageLatencyMs == times.Average() && report.MaxLatencyMs == times.Max() &&
            report.DurationMs == (rows.Length > 0 ? rows[^1].Millis - rows[0].Millis : 0), "timings");
        Console.WriteLine($"PASS v2 attempts={attempts.Length} located={counts.Located} gaps={gaps} keys={keys.Count} masks={report.TileMasks} stop={counts.StopReason}");
    }
}
