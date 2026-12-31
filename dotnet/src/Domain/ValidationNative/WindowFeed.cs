namespace MahjongCodex.Domain.Validation;

internal sealed record WindowInfo(Target Target, string Path, string Title,
    string ClassName, bool Visible, bool Minimized, bool Obscured, nint Monitor, uint ThreadId);

internal interface IWindowApi
{
    nint[] Enumerate();
    WindowInfo? Inspect(nint handle);
    byte[]? Capture(Target target, CancellationToken token);
}

/// <summary>Requires an explicit Find on this instance. Never selects or follows another window.</summary>
public sealed class WindowFeed : IFeed
{
    private readonly IWindowApi api;
    private Dictionary<Target, WindowInfo> choices = new();
    private readonly object discovery = new();
    // PrintWindow may block inside a foreign renderer. Bound outstanding native work across feeds.
    private static int busy;
    public WindowFeed() : this(new NativeWindows()) { }
    internal WindowFeed(IWindowApi api) => this.api = api;

    internal static bool SteamPath(string path)
    {
        if (path.Length < 4 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\')
            return false;
        var parts = path.Split('\\');
        return parts.Length >= 5 && parts.Skip(1).All(part => !string.IsNullOrWhiteSpace(part)
            && !part.EndsWith('.') && !part.EndsWith(' ') && part.IndexOfAny([':', '/', '\0']) < 0)
            && parts[^4].Equals("steamapps", StringComparison.OrdinalIgnoreCase)
            && parts[^3].Equals("common", StringComparison.OrdinalIgnoreCase)
            && parts[^1].Equals("Jantama_MahjongSoul.exe", StringComparison.OrdinalIgnoreCase);
    }

    internal static string? AuthorizedTitle()
    {
        string? title = Environment.GetEnvironmentVariable("MAHJONG_VALIDATION_TITLE", EnvironmentVariableTarget.Process);
        return string.IsNullOrWhiteSpace(title) || title.Length >= 511 || title != title.Trim() ||
            title.Any(char.IsControl) || title.IndexOfAny(['*', '?', '[', ']']) >= 0 ? null : title;
    }

    private static bool Eligible(WindowInfo info, nint handle, string title)
    {
        var t = info.Target;
        return handle != 0 && t.Handle == handle && t.Pid > 0 && t.Revision > 0 &&
            info.ThreadId != 0 && info.Monitor != 0 && info.Visible && !info.Minimized && !info.Obscured &&
            t.Width is > 0 and <= 8192 && t.Height is > 0 and <= 8192 &&
            t.Width * t.Height <= 16_777_216 && t.MonitorWidth >= t.Width && t.MonitorHeight >= t.Height &&
            t.Dpi > 0 && info.ClassName == "UnityWndClass" && SteamPath(info.Path) &&
            info.Title == title;
    }

    public Target[] Find()
    {
        lock (discovery)
        {
            Volatile.Write(ref choices, new());
            var found = new Dictionary<Target, WindowInfo>();
            try
            {
                var title = AuthorizedTitle();
                if (title == null) return [];
                foreach (var h in api.Enumerate().Distinct())
                {
                    if (AuthorizedTitle() != title) return [];
                    if (h != 0 && api.Inspect(h) is { } info && Eligible(info, h, title))
                        found.Add(info.Target, info);
                }
                if (AuthorizedTitle() != title) return [];
            }
            catch (Exception) { return []; }
            Volatile.Write(ref choices, found);
            return found.Keys.ToArray();
        }
    }

    public Pixels? Grab(Target target, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var selected = Volatile.Read(ref choices);
        if (target is null || !selected.TryGetValue(target, out var expected) ||
            AuthorizedTitle() != expected.Title || Interlocked.CompareExchange(ref busy, 1, 0) != 0) return null;

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(1));
        var stop = deadline.Token;
        Task<Pixels?> pending;
        try
        {
            pending = Task.Run(() =>
            {
                try
                {
                    bool Granted() => ReferenceEquals(selected, Volatile.Read(ref choices)) &&
                        AuthorizedTitle() == expected.Title;
                    bool Same() => Granted() && api.Inspect(target.Handle) == expected && Granted();

                    stop.ThrowIfCancellationRequested();
                    if (!Same()) return null;
                    stop.ThrowIfCancellationRequested();
                    var bytes = api.Capture(target, stop);
                    if (bytes is null || stop.IsCancellationRequested || !Same()) return null;
                    var result = ConvertFrame(target, bytes);
                    return stop.IsCancellationRequested || !ReferenceEquals(selected, Volatile.Read(ref choices))
                        ? null : result;
                }
                catch (Exception) { return null; }
                finally { Volatile.Write(ref busy, 0); }
            });
        }
        catch (Exception)
        {
            Volatile.Write(ref busy, 0);
            return null;
        }
        try
        {
            var result = pending.WaitAsync(stop).GetAwaiter().GetResult();
            token.ThrowIfCancellationRequested();
            return stop.IsCancellationRequested || AuthorizedTitle() != expected.Title ||
                !ReferenceEquals(selected, Volatile.Read(ref choices)) ? null : result;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; }
    }

    private static Pixels? ConvertFrame(Target target, byte[] bgra)
    {
        int count = target.Width * target.Height;
        if (bgra.Length != count * 4) return null;
        var bgr = new byte[count * 3];
        bool varied = false;
        for (int i = 0, j = 0; i < bgra.Length; i += 4, j += 3)
        {
            bgr[j] = bgra[i];
            bgr[j + 1] = bgra[i + 1];
            bgr[j + 2] = bgra[i + 2];
            varied |= bgra[i] != bgra[0] || bgra[i + 1] != bgra[1] || bgra[i + 2] != bgra[2];
        }
        return varied ? new(target.Width, target.Height, bgr) : null;
    }
}
