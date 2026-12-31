using System.Collections.Immutable;
using MahjongCodex.Domain;

namespace MahjongCodex.Vision;

public readonly record struct Size(int Width, int Height);

public static class Coordinates
{
    // Round each edge independently, as in capture.table_rect.
    public static PixelRect Table(PixelRect client, PixelRect? region = null, Size? basis = null)
    {
        if (client.Width <= 0 || client.Height <= 0)
            throw new ArgumentException("client");
        if (region is not { } box) return client;
        var size = basis ?? new Size(client.Width, client.Height);
        if (!Contains(size, box)) throw new ArgumentException("region");

        static int Edge(int value, int extent, int original) =>
            (int)Math.Round((double)value * extent / original, MidpointRounding.ToEven);
        int l = Edge(box.Left, client.Width, size.Width);
        int t = Edge(box.Top, client.Height, size.Height);
        int w = Edge(box.Left + box.Width, client.Width, size.Width) - l;
        int h = Edge(box.Top + box.Height, client.Height, size.Height) - t;
        if (w <= 0 || h <= 0) throw new ArgumentException("region");
        return new(checked(client.Left + l), checked(client.Top + t), w, h);
    }

    internal static bool Contains(Size size, PixelRect r) =>
        r.Left >= 0 && r.Top >= 0 && r.Width > 0 && r.Height > 0 &&
        (long)r.Left + r.Width <= size.Width && (long)r.Top + r.Height <= size.Height;
}

public readonly record struct Anchor(PixelRect Rect, double Confidence);
public readonly record struct Region(PixelRect Local, PixelRect Screen);
public sealed record Scan(long FrameSeq, string? CalibrationId, double Confidence, bool Full,
    ImmutableDictionary<string, Region> Regions, ImmutableArray<string> Refresh,
    ImmutableArray<string> Pending, string? Reason);

public interface IRegionRecognizer
{
    // Only stable regions in the same frame/calibration. Unknown values remain null.
    ValueTask<ImmutableArray<Observation>> RecognizeAsync(Frame frame, Scan scan, CancellationToken token);
}

// One tracker per session. Content revisions come from the local frame-difference provider.
public sealed class SteamRegions
{
    private readonly Size basis;
    private readonly KeyValuePair<string, PixelRect>[] layout;
    private readonly int interval, stable;
    private readonly double threshold;
    private readonly Dictionary<string, (long Revision, long Count)> cache = new();
    private (PixelRect Frame, int Dpi, PixelRect Anchor)? geometry;
    private long version, lastSeq = -1;
    private TimeSpan lastStamp;
    private int age;

    public SteamRegions(Size basis, IReadOnlyDictionary<string, PixelRect> layout,
        int fullInterval = 30, int stableFrames = 2, double minConfidence = 0.9)
    {
        if (fullInterval < 1 || stableFrames < 1 || minConfidence is not (> 0 and <= 1) ||
            layout.Count == 0 || layout.Any(p => string.IsNullOrWhiteSpace(p.Key) ||
                !Coordinates.Contains(basis, p.Value)))
            throw new ArgumentException("configuration");
        this.basis = basis;
        this.layout = layout.ToArray();
        (interval, stable, threshold) = (fullInterval, stableFrames, minConfidence);
    }

    public void Invalidate()
    {
        geometry = null;
        age = 0;
        cache.Clear();
    }

    public Scan Track(Frame frame, Anchor? anchor, IReadOnlyDictionary<string, long> revisions) =>
        Track(frame.Seq, frame.Captured, frame.Rect, frame.Dpi, anchor, revisions,
            frame.Valid ? null : "invalid");

    public Scan Track(long seq, TimeSpan captured, PixelRect frame, int dpi, Anchor? anchor,
        IReadOnlyDictionary<string, long> revisions, string? failure = null)
    {
        Scan Reject(string reason)
        {
            Invalidate();
            return new(seq, null, 0, false, ImmutableDictionary<string, Region>.Empty, [], [], reason);
        }

        if (failure != null)
        {
            if (seq > lastSeq)
            {
                lastSeq = seq;
                if (captured > lastStamp) lastStamp = captured;
            }
            return Reject(failure);
        }
        if (seq <= lastSeq || captured < lastStamp) return Reject("order");
        if (seq != lastSeq + 1) Invalidate();
        (lastSeq, lastStamp) = (seq, captured);
        if (frame.Width <= 0 || frame.Height <= 0 || dpi <= 0) return Reject("geometry");
        if (anchor is not { } a || !(a.Confidence >= threshold && a.Confidence <= 1) ||
            !Coordinates.Contains(new(frame.Width, frame.Height), a.Rect)) return Reject("anchor");

        if (geometry != (frame, dpi, a.Rect))
        {
            Invalidate();
            version++;
            geometry = (frame, dpi, a.Rect);
        }

        bool full = age == 0;
        age = (age + 1) % interval;
        var regions = ImmutableDictionary.CreateBuilder<string, Region>();
        var pending = ImmutableArray.CreateBuilder<string>();
        var refresh = ImmutableArray.CreateBuilder<string>();
        foreach (var (name, box) in layout)
        {
            if (!revisions.TryGetValue(name, out var revision)) return Reject("uncertain");
            PixelRect local, screen;
            try
            {
                local = Coordinates.Table(a.Rect, box, basis);
                screen = Coordinates.Table(frame, local);
            }
            catch (ArgumentException) { return Reject("scale"); }
            catch (OverflowException) { return Reject("geometry"); }

            var count = cache.TryGetValue(name, out var old) && revision == old.Revision
                ? old.Count + 1 : 1;
            cache[name] = (revision, count);
            if (count < stable) pending.Add(name);
            else
            {
                regions.Add(name, new(local, screen));
                if (full || count == stable) refresh.Add(name);
            }
        }
        return new(seq, $"steam-{version}", a.Confidence, full, regions.ToImmutable(),
            refresh.ToImmutable(), pending.ToImmutable(), null);
    }
}
