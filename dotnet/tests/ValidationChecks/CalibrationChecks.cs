using System.IO;
using System.Text.Json;
using MahjongCodex.Domain.Validation;
using MahjongCodex.Replay;
using MahjongCodex.ValidationCenter;

internal static partial class Checks
{
    static Pixels Row(int count, bool draw = false, int lifted = -1, int shift = 0, int scale = 1)
    {
        int w = 960 * scale, h = 540 * scale;
        var frame = new Pixels(w, h, new byte[w * h * 3]);
        for (int t = 0; t < count + (draw ? 1 : 0); t++)
        for (int y = 0; y < 56 * scale; y++)
        for (int x = 0; x < 40 * scale; x++)
        {
            int i = 3 * (((455 - (t == lifted ? 10 : 0)) * scale + y) * w +
                (180 + t * 42 + (t == count ? 17 : 0) + shift) * scale + x);
            if (x / scale is >= 12 and < 24 && y / scale is >= 14 and < 32)
                frame.Bgr[i + t % 3] = 220;
            else frame.Bgr[i] = frame.Bgr[i + 1] = frame.Bgr[i + 2] = 240;
        }
        return frame;
    }

    private sealed class Scripted : IFeed
    {
        private readonly Target chosen = new(1, 2, 3, 0, 0, 960, 540, 96, 960, 540);
        public Target[] Find() => [chosen];
        private int step;
        public Pixels Grab(Target t, CancellationToken ct) => ++step is 4 or 5 ? Row(0) : Row(13);
    }

    static void CalibrationChecks(string root)
    {
        Need(!Coordinator.PauseRequired(30001) && !Coordinator.PauseRequired(119999) &&
            Coordinator.PauseRequired(120000), "wait without stopping");
        Need(HandLocator.Aligned(new(259,1077,1427,166), new(260,1085,1425,158)), "observed bottom");
        foreach (int scale in new[]{1,2,3})
        {
            var detector = new HandLocator();
            foreach (int n in new[] {13,10,7,4,1})
            foreach (bool draw in new[] {false,true})
            {
                var image = Row(n, draw, n > 1 ? 1 : -1, scale: scale);
                detector.Inspect(image, default);
                var result = detector.Inspect(image, default);
                Need(result.Table && result.Readings[0].Region == "hand" &&
                    result.Readings.Any(r => r.Region == "draw") == draw &&
                    detector.Row!.Tiles.Length == n + (draw ? 1 : 0), $"slots {scale} {n} {draw}");
            }
            detector.Reset();
            detector.Inspect(Row(4), default);
            Need(!detector.Inspect(Row(4), default).Table, "no cold short row");
        }
        var seed = new HandLocator();
        var sample = Row(13);
        seed.Inspect(sample, default);
        seed.Inspect(sample, default);
        var tiles = new TileSamples();
        Need(tiles.Collect(sample, seed.Row).Length == 0, "no first-frame sample");
        var glyphs = tiles.Collect(sample, seed.Row);
        Need(glyphs.Length == 3 && tiles.Collect(sample, seed.Row).Length == 0, "stable independent glyphs");
        Array.Fill(sample.Bgr, (byte)12, 0, 3 * 960 * 400);
        var other = new TileSamples();
        other.Collect(sample, seed.Row);
        var clean = other.Collect(sample, seed.Row);
        Need(clean.Length == 3 && clean[0].SequenceEqual(glyphs[0]), "no background in sample");
        Need(other.Collect(sample, null).Length == 0 && other.Collect(sample, seed.Row).Length == 0,
            "gap invalidates sample");
        using (var j = new ValidationJournal(root))
        {
            var counters = j.BeginCalibration();
            var o = seed.Inspect(sample, default);
            j.Append(new(1, 0, 960, 540, 96, 1, o), SafeView.Render(o, 960, 540, seed.Row));
            counters.Record(0, CaptureOutcome.Located, 13, 1);
            foreach (var g in glyphs) j.AddTileMask(g);
            Need(Directory.GetFiles(Path.Combine(j.SessionDirectory, "tiles")).Length == 3, "sample output");
        }

        string? path = null;
        using (var c = new Coordinator(true, new Scripted(), new HandLocator(), () =>
        {
            var journal = new ValidationJournal(root);
            path = journal.SessionDirectory;
            return journal;
        }))
        {
            c.Execute(ActionId.Detect);
            c.Execute(ActionId.Start);
            Await(() => c.Current.Frames >= 4 || c.Current.Phase == Phase.Fault, "recovery");
            Need(c.Current.Keys == 1 && c.Current.Faults == 1 && c.Current.Events.Any(s => s.Contains("重新定位")),
                "dedup after gap");
            c.Execute(ActionId.Stop);
        }
        Need(!Directory.Exists(Path.Combine(path!, "tiles")), "no opt-in no tile masks");
        using var summary = JsonDocument.Parse(File.ReadAllText(Path.Combine(path!, "summary.json")));
        var cal = summary.RootElement.GetProperty("Calibration");
        Need(cal.GetProperty("StopReason").GetString() == "Manual" && cal.GetProperty("Gaps").GetInt32() == 1,
            "manual stop + one gap");
        Need(File.ReadLines(Path.Combine(path!, "attempts.jsonl")).Count() == cal.GetProperty("Attempts").GetInt32(),
            "attempt ledger");
    }

    static void Regression(string source)
    {
        var samples = ValidationJournal.Replay(source).ToArray();
        Need(samples.Length == 50 && samples.Count(s => s.Observation.Table) == 44, "reference counts");
        var dest = Path.GetFullPath(Path.Combine("scratch", "recheck-" + Guid.NewGuid().ToString("N")));
        using var journal = new ValidationJournal(dest);
        var trace = journal.BeginCalibration();
        foreach (var s in samples)
        {
            var png = s.Observation.Table ? File.ReadAllBytes(Path.Combine(source, "clips", $"{s.Seq:D12}.png")) : null;
            var events = journal.Append(s, png);
            trace.Record(s.Millis, png == null ? CaptureOutcome.Missing : CaptureOutcome.Located, 0, s.Seq);
            Need(!events.Contains("手牌变化"), "no invented discard");
            if (s.Seq is 8 or 29) Need(events.SequenceEqual(["重新定位"]), "same pattern");
        }
        Need(journal.Keys == 4 && journal.Faults == 6 && trace.Gaps == 6, "recorded key and gap counts");
        trace.Stop = CaptureStop.Completed;
        journal.Finish();
        Console.WriteLine(journal.SessionDirectory);
        Console.WriteLine("PASS offline replay rows=50 uncalibrated=44 gaps=6 keys=4 duplicate_recoveries=2");
    }
}
