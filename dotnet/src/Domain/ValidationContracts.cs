namespace MahjongCodex.Domain.Validation;

// Raw pixels stay within the selected source and analyser. Only derived values reach the UI and journal.
public sealed record Target(nint Handle, int Pid, long Revision, int X, int Y, int Width, int Height,
    int Dpi, int MonitorWidth, int MonitorHeight);
public sealed record Pixels(int Width, int Height, byte[] Bgr);
public sealed record Box(int X, int Y, int Width, int Height);
public sealed record Reading(string Region, Box Bounds, string[] Values, double Confidence);
public sealed record Observation(bool Table, bool End, Reading[] Readings, string[] Issues);
public sealed record Sample(long Seq, long Millis, int Width, int Height, int Dpi, int LatencyMs,
    Observation Observation);
public enum Phase { Idle, Ready, Waiting, Running, Paused, Stopped, Fault }
public enum ActionId { Detect, Start, Pause, Resume, Stop, Emergency }
public sealed record Status(Phase Phase, bool Offline, Target[] Choices, int Selected, string Message,
    long Frames, int Keys, int Faults, double Fps, int LatencyMs, byte[]? PreviewPng,
    Reading[] Readings, string[] Events);
public interface IControl : IDisposable
{
    Status Current { get; }
    event Action<Status>? Changed;
    void Execute(ActionId action, int selected = 0);
}
public interface IFeed
{
    Target[] Find();
    // Must verify target before and after grabbing. Null means no usable picture.
    Pixels? Grab(Target target, CancellationToken token);
}
public interface IAnalyser
{
    Observation Inspect(Pixels pixels, CancellationToken token);
}
public interface IJournal : IDisposable
{
    int Keys { get; }
    int Faults { get; }
    string[] Append(Sample sample, byte[]? safePng);
    void Finish();
}
