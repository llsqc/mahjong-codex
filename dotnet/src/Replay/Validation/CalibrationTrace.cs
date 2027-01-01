using System.Diagnostics;
using System.Security.Cryptography;
using MahjongCodex.Domain.Validation;

namespace MahjongCodex.Replay;

public enum CaptureOutcome { Located, Unstable, Missing, WindowUnavailable, FrameRejected, Cancelled, Error }
public enum CaptureStop { Closed, Manual, Emergency, TimeLimit, Fault, Completed }

// Optional V2 telemetry for a calibration session. No arbitrary strings or source pixels.
public sealed class CalibrationTrace
{
    internal FileStream Stream { get; }
    internal CalibrationTrace(FileStream stream) => Stream = stream;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Dictionary<CaptureOutcome, int> counts = new();
    private long attempts;
    private bool inGap;
    private string? previous;
    private long reference;
    public CaptureStop Stop { get; set; } = CaptureStop.Closed;
    public int Gaps { get; private set; }
    public int Located => counts.GetValueOrDefault(CaptureOutcome.Located);
    public long Attempts => attempts;

    public void Record(long millis, CaptureOutcome outcome, int candidates, long? sequence)
    {
        counts[outcome] = counts.GetValueOrDefault(outcome) + 1;
        System.Text.Json.JsonSerializer.Serialize(Stream, new
        {
            Attempt = ++attempts, Millis = millis, Outcome = outcome.ToString(), Candidates = candidates,
            Seq = sequence, KeySeq = outcome == CaptureOutcome.Located ? reference : (long?)null
        });
        Stream.WriteByte(10);
        Stream.Flush();
    }

    internal (string[], bool) Transition(Sample sample, byte[]? png)
    {
        if (!sample.Observation.Table)
        {
            if (inGap) return ([], false);
            inGap = true;
            Gaps++;
            return (["定位中断"], false);
        }
        if (png == null) throw new InvalidDataException();
        string fingerprint = Convert.ToHexString(SHA256.HashData(png));
        List<string> events = [];
        bool changed = fingerprint != previous;
        if (inGap) events.Add("重新定位");
        if (previous == null) events.Add("首次定位");
        else if (changed) events.Add("轮廓更新");
        if (changed) reference = sample.Seq;
        inGap = false;
        previous = fingerprint;
        return (events.ToArray(), changed);
    }

    internal object Summary() => new
    {
        Attempts, Located, Uncalibrated = Located, Gaps,
        StopReason = Stop.ToString(), ElapsedMs = clock.ElapsedMilliseconds,
        Outcomes = counts.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value)
    };
}
