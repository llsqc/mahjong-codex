using System.IO;
using MahjongCodex.Domain.Validation;
using MahjongCodex.Replay;
using MahjongCodex.ValidationCenter;
using MahjongCodex.Vision;

internal static partial class Checks
{
    private static int count;
    private static void Need(bool pass, string name)
    {
        if (!pass) throw new Exception(name);
        count++;
    }

    private static void Await(Func<bool> condition, string name, int ms = 5000) =>
        Need(SpinWait.SpinUntil(condition, ms), name);

    private sealed class Fake : IFeed
    {
        public Target Target = new(2, 2, 1, 0, 0, 960, 540, 144, 1920, 1080);
        public int Calls;
        public byte[]? Last;
        public bool Lost;
        public bool Resize;
        public Target[] Find() => [Lost ? Target with { Revision = 9 } : Target];
        public Pixels? Grab(Target target, CancellationToken token)
        {
            Interlocked.Increment(ref Calls);
            if (Lost) return null;
            if (Resize)
            {
                Resize = false;
                Target = Target with { X = 30, Dpi = 168 };
                return null;
            }
            if (target != Target) return null;
            var image = TableAnalyser.Fixture(1);
            Last = image.Bgr;
            return image;
        }
    }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args is ["--offline-replay", var directory]) { Regression(directory); return; }
        var root = Path.GetFullPath(Path.Combine("scratch", "validation-" + Guid.NewGuid().ToString("N")));
        Console.WriteLine(root);
        Need(Program.CanLaunch([], null, 1000), "default offline");
        foreach (string? invalid in new[] { null, "", "-1", "909", "1001", "yes" })
            Need(!Program.CanLaunch(["--steam"], invalid, 1000), "blocked");
        Need(!Program.CanLaunch(["--steam", "1"], "999", 1000), "unexpected args");
        Need(Program.CanLaunch(["--steam"], "990", 1000), "fresh time only");
        var target = new Fake();
        using (var c = new Coordinator(true, target, new TableAnalyser(), () => new ValidationJournal(root)))
        {
            c.Execute(ActionId.Start);
            Need(target.Calls == 0, "no target");
            c.Execute(ActionId.Detect);
            c.Execute(ActionId.Start, 2);
            Need(target.Calls == 0, "bad index");
            target.Resize = true;
            c.Execute(ActionId.Start);
            Await(() => c.Current.Frames > 0, "first safe frame");
            Need(c.Current.Choices[0].Dpi == 168 && c.Current.Choices[0].X == 30, "DPI refresh");
            c.Execute(ActionId.Pause);
            int n = target.Calls;
            long pausedAt = c.Current.Frames;
            Thread.Sleep(450);
            Need(c.Current.PreviewPng == null && c.Current.Phase == Phase.Paused && n == target.Calls, "pause");
            Need(target.Last!.All(b => b == 0), "clear source");
            target.Lost = true;
            c.Execute(ActionId.Resume);
            Await(() => c.Current.Phase == Phase.Paused, "identity lost");
            Need(c.Current.Frames == pausedAt && target.Calls == n + 1, "no substitution");
            c.Execute(ActionId.Emergency);
            Await(() => c.Current.Choices.Length == 0 && c.Current.Phase == Phase.Stopped, "emergency");
        }
        using (var failed = new Coordinator(true, new Fake(), new TableAnalyser(), () => throw new IOException("private")))
        {
            failed.Execute(ActionId.Detect);
            failed.Execute(ActionId.Start);
            Await(() => failed.Current.Phase == Phase.Fault, "write error");
            Need(!failed.Current.Message.Contains("private"), "no path leak");
        }
        // Exercise authorized-mode controls with an injected in-memory feed, never the native adapter.
        var injected = new Fake();
        using (var once = new Coordinator(false, injected, new HandLocator(), () => new ValidationJournal(root + "-cancelled")))
        {
            once.Execute(ActionId.Detect);
            once.Execute(ActionId.Start);
            once.Execute(ActionId.Emergency);
            Await(() => once.Current.Phase == Phase.Stopped && once.Current.Choices.Length == 0, "cancel before capture");
            Thread.Sleep(300);
            once.Execute(ActionId.Detect);
            Need(injected.Calls == 0 && once.Current.Choices.Length == 0, "authorization consumed");
        }
        CalibrationChecks(root + "-v2");
        CheckColdStart(root);
        Stress(root);
        string? dir = null;
        using (var c = new Coordinator(true, new DemoFeed(), new TableAnalyser(), () =>
        {
            var log = new ValidationJournal(root);
            dir = log.SessionDirectory;
            return log;
        }))
        {
            c.Execute(ActionId.Detect);
            c.Execute(ActionId.Start);
            Await(() => c.Current.Phase is Phase.Stopped or Phase.Fault, "end timeout", 45000);
            Need(c.Current.Phase == Phase.Stopped && c.Current.Frames == 60, $"completion {c.Current.Frames}");
            Need(c.Current.Keys > 10 && c.Current.PreviewPng == null, "saved");
        }
        var replay = ValidationJournal.Replay(dir!).ToArray();
        Need(replay.Length == 60 && replay[^1].Observation.End && replay[..^1].All(s => s.Observation.Table), "replay");
        Need(replay[0].Observation.Readings.Single(r => r.Region == "hand").Values.Contains("m0"), "red five");
        Console.WriteLine($"PASS checks={count} p95={replay.OrderBy(r => r.LatencyMs).ElementAt(56).LatencyMs}ms");
        Console.WriteLine(dir);
    }

    private static void Stress(string root)
    {
        var analyser = new TableAnalyser();
        var start = System.Diagnostics.Stopwatch.StartNew();
        using var log = new ValidationJournal(root);
        var times = new List<double>();
        for (int i = 0; i < 600; i++)
        {
            long stamp = start.ElapsedTicks;
            var frame = TableAnalyser.Fixture(i == 599 ? 60 : i % 59 + 1);
            var result = analyser.Inspect(frame, default);
            if (i == 301) result = result with { Issues = ["unstable"] };
            var safe = SafeView.Render(result, frame.Width, frame.Height);
            double elapsed = (start.ElapsedTicks - stamp) * 1000d / System.Diagnostics.Stopwatch.Frequency;
            times.Add(elapsed);
            log.Append(new(i + 1, 100 * i, frame.Width, frame.Height, 168, (int)elapsed, result), safe);
        }
        log.Finish();
        Need(log.Faults == 1 && Directory.GetFiles(Path.Combine(log.SessionDirectory, "clips")).Length == 41,
            "single fault window");
        Need(ValidationJournal.Replay(log.SessionDirectory).Count() == 600, "continuous replay");
        Console.WriteLine($"stress frames=600 elapsed={start.Elapsed.TotalSeconds:F2}s p95={times.Order().ElementAt(569):F1}ms clips=41");
    }

    private static void CheckColdStart(string root)
    {
        var detector = new HandLocator();
        foreach (int scale in new[] { 1, 2, 3 })
        {
            int w = 960 * scale, h = 540 * scale;
            byte[] raw = new byte[3 * w * h];
            var p = new Pixels(w, h, raw);
            Need(!detector.Inspect(p, default).Table, "black");
            for (int t = 0; t < 13; t++)
            for (int y = 0; y < 56 * scale; ++y)
            for (int x = 0; x < 40 * scale; ++x)
            {
                int i = 3 * ((455 * scale + y) * w + (180 + t * 42) * scale + x);
                if (x / scale is >= 12 and < 24 && y / scale is >= 14 and < 32) raw[i + 2] = 220;
                else raw[i] = raw[i + 1] = raw[i + 2] = 240;
            }
            Need(!detector.Inspect(p, default).Table, "transient");
            var o = detector.Inspect(p, default);
            Need(o.Table && o.Readings.Single().Values.Length == 0 && detector.Row?.Tiles.Length == 13, "geometry only");
            var preview = SafeView.Render(o, w, h, detector.Row);
            Array.Fill(raw, (byte)127, 0, w * h);
            var other = detector.Inspect(p, default);
            Need(preview!.SequenceEqual(SafeView.Render(other, w, h, detector.Row)!), "unrelated pixels ignored");
            using var log = new ValidationJournal(root);
            log.Append(new(1, 0, w, h, 168, 1, o), preview);
            Need(log.Keys == 1 && log.Faults == 1, "unknown not scored");
        }
    }
}
