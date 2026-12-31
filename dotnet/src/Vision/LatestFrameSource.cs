using System.Collections.Immutable;
using System.Threading.Channels;
using MahjongCodex.Domain;

namespace MahjongCodex.Vision;

// Identity includes an opaque title revision, never the caption itself.
public readonly record struct WindowId(nint Handle, int Process, int Thread, long TitleRevision);
public enum Visibility { Unknown, Visible, Lost, Hidden, Minimized, Occluded }
public readonly record struct WindowInfo(WindowId Id, Visibility State, PixelRect Client,
    int Dpi, PixelRect? Extended = null, PixelRect? Outer = null);

public interface IFrameHandle : IDisposable
{
    Size Surface { get; }
    // Return an independent immutable crop, or null for a black/unusable crop.
    ValueTask<ImmutableArray<byte>?> CopyBgrAsync(PixelRect local, CancellationToken token);
}

// Push boundary for a single selected window. The producer owns its subscription.
// Publish transfers exclusive ownership even when the slot has already closed.
public sealed class LatestFrameSource : IFrameSource
{
    private sealed record Sample(long Seq, TimeSpan Stamp, PixelRect Table, int Dpi,
        PixelRect Crop, IFrameHandle? Handle, string? Failure);

    private readonly Channel<Sample> slot = Channel.CreateBounded<Sample>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest },
        sample => sample.Handle?.Dispose());
    private readonly Lock sync = new();
    private readonly SemaphoreSlim reader = new(1, 1);
    private readonly CancellationTokenSource stopping = new();
    private readonly WindowId target;
    private readonly IClock clock;
    private readonly PixelRect? region;
    private readonly Size? basis;
    private long seq;
    private string? terminal;
    private string? pendingFailure;
    private Task? closing;

    public string? LastFailure { get; private set; }

    public LatestFrameSource(WindowId target, IClock clock, PixelRect? region = null, Size? basis = null)
    {
        if (target.Handle == 0 || target.Process <= 0 || target.Thread <= 0)
            throw new ArgumentException("target");
        (this.target, this.clock, this.region, this.basis) = (target, clock, region, basis);
    }

    private string? Inspect(WindowInfo info)
    {
        if (info.State == Visibility.Lost || info.Id.Process == 0) return terminal = "lost";
        if (info.Id != target) return terminal = "identity";
        return info.State switch
        {
            Visibility.Visible => null,
            Visibility.Hidden => "hidden",
            Visibility.Occluded => "occluded",
            Visibility.Minimized => "minimized",
            _ => "uncertain"
        };
    }

    private Sample Prepare(WindowInfo before, WindowInfo after, IFrameHandle? handle)
    {
        var number = checked(++seq);
        var stamp = clock.Now;
        Sample Reject(string reason) => new(number, stamp, default, 0, default, null, reason);
        if (terminal != null) return Reject(terminal);
        var initial = Inspect(before);
        var final = Inspect(after);
        if ((terminal ?? initial ?? final) is { } failure) return Reject(failure);
        if (before != after) return Reject("changed");
        if (handle == null) return Reject("unavailable");
        if (before.Dpi <= 0) return Reject("geometry");

        try
        {
            var table = Coordinates.Table(before.Client, region, basis);
            var size = handle.Surface;
            PixelRect? bounds = null;
            foreach (var candidate in new[] { before.Extended, before.Outer, before.Client })
            {
                if (candidate is not { } r || r.Width != size.Width || r.Height != size.Height) continue;
                if (bounds != null && bounds != r) return Reject("geometry");
                bounds = r;
            }
            if (bounds is not { } origin) return Reject("geometry");
            var crop = table with { Left = checked(table.Left - origin.Left), Top = checked(table.Top - origin.Top) };
            if (!Coordinates.Contains(size, crop)) return Reject("geometry");
            return new(number, stamp, table, before.Dpi, crop, handle, null);
        }
        catch (ArgumentException) { return Reject("region"); }
        catch (OverflowException) { return Reject("geometry"); }
    }

    public void Publish(WindowInfo before, WindowInfo after, IFrameHandle? handle)
    {
        try
        {
            lock (sync)
            {
                if (closing != null) return;
                var sample = Prepare(before, after, handle);
                if (sample.Failure != null) pendingFailure = sample.Failure;
                // Drop callback runs after insertion. The channel now owns any accepted handle.
                if (sample.Handle != null) handle = null;
                if (!slot.Writer.TryWrite(sample)) sample.Handle?.Dispose();
            }
        }
        finally { handle?.Dispose(); }
    }

    // Called under sync. Never consume a newer recovery frame with the pause.
    private bool TakeFailure()
    {
        if (pendingFailure == null) return false;
        LastFailure = pendingFailure;
        pendingFailure = null;
        if (slot.Reader.TryPeek(out var head) && head.Failure != null)
            slot.Reader.TryRead(out _);
        return true;
    }

    public async ValueTask<Frame?> ReadAsync(CancellationToken cancellationToken)
    {
        await reader.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (sync)
            {
                if (closing != null) return null;
            }
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stopping.Token);
            var token = linked.Token;
            if (!await slot.Reader.WaitToReadAsync(token).ConfigureAwait(false)) return null;
            Sample sample;
            lock (sync)
            {
                token.ThrowIfCancellationRequested();
                if (TakeFailure()) return null;
                if (!slot.Reader.TryRead(out var next)) return null;
                sample = next;
            }
            using var handle = sample.Handle;
            token.ThrowIfCancellationRequested();
            if (handle == null)
            {
                LastFailure = sample.Failure;
                return null;
            }
            LastFailure = "unavailable";
            var pixels = await handle.CopyBgrAsync(sample.Crop, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            lock (sync)
            {
                if (TakeFailure()) return null;
            }
            var frame = new Frame(sample.Seq, sample.Stamp, sample.Table, sample.Dpi, pixels);
            LastFailure = frame.Valid ? null : "black";
            return frame;
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally { reader.Release(); }
    }

    public ValueTask DisposeAsync()
    {
        lock (sync) return new(closing ??= CloseAsync());
    }

    private async Task CloseAsync()
    {
        slot.Writer.TryComplete();
        try { await stopping.CancelAsync().ConfigureAwait(false); }
        finally
        {
            await reader.WaitAsync().ConfigureAwait(false);
            try
            {
                if (slot.Reader.TryRead(out var sample)) sample.Handle?.Dispose();
            }
            finally
            {
                stopping.Dispose();
                reader.Release();
            }
        }
    }
}
