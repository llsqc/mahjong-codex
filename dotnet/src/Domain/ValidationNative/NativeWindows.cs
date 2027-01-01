using System.Runtime.InteropServices;
using System.Text;

namespace MahjongCodex.Domain.Validation;

internal sealed partial class NativeWindows : IWindowApi
{
    public nint[] Enumerate()
    {
        if (!OperatingSystem.IsWindows() || WindowFeed.AuthorizedTitle() == null) return [];
        var handles = new List<nint>();
        return EnumWindows((handle, _) => { handles.Add(handle); return true; }, 0)
            ? handles.ToArray() : [];
    }

    public WindowInfo? Inspect(nint handle)
    {
        if (!OperatingSystem.IsWindows() || handle == 0 || WindowFeed.AuthorizedTitle() is not { } authorized) return null;
        try
        {
            using var scope = new PhysicalPixels();
            var name = new StringBuilder(256);
            if (!IsWindowVisible(handle) || IsIconic(handle) || GetWindow(handle, 4) != 0 ||
                GetClassNameW(handle, name, name.Capacity) == 0 || name.ToString() != "UnityWndClass" ||
                DwmGetWindowAttribute(handle, 14, out int cloaked, 4) != 0 || cloaked != 0) return null;

            uint thread = GetWindowThreadProcessId(handle, out int pid);
            if (thread == 0 || pid <= 0) return null;
            using var process = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if (process.IsInvalid || !GetProcessTimes(process, out long started, out _, out _, out _) ||
                !GetExitCodeProcess(process, out uint code) || code != 259) return null; // STILL_ACTIVE
            var buffer = new StringBuilder(32768);
            int size = buffer.Capacity;
            if (!QueryFullProcessImageNameW(process, 0, buffer, ref size)) return null;
            string path = buffer.ToString();
            if (!WindowFeed.SteamPath(path) || GetDriveTypeW(path[..3]) != 3) return null;
            var title = new StringBuilder(512);
            if (GetWindowTextW(handle, title, title.Capacity) is <= 0 or >= 511 ||
                title.ToString() != authorized) return null;

            nint monitor = MonitorFromWindow(handle, 0);
            var screen = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            var origin = new Point();
            if (monitor == 0 || !GetMonitorInfoW(monitor, ref screen) ||
                !GetClientRect(handle, out var client) || !ClientToScreen(handle, ref origin)) return null;
            int width = checked(client.Right - client.Left), height = checked(client.Bottom - client.Top);
            var area = screen.Bounds;
            if (!Fits(area, origin.X, origin.Y, width, height)) return null;
            var target = new Target(handle, pid, started, origin.X, origin.Y, width, height,
                GetDpiForWindow(handle), checked(area.Right - area.Left), checked(area.Bottom - area.Top));
            if (Obscured(target) || GetWindowThreadProcessId(handle, out int current) != thread || current != pid)
                return null;
            return new(target, path, title.ToString(), name.ToString(), true, false, false, monitor, thread);
        }
        catch (Exception) { return null; }
    }

    internal static bool Fits(Rect area, int x, int y, int width, int height) =>
        width > 0 && height > 0 && x >= area.Left && y >= area.Top &&
        (long)x + width <= area.Right && (long)y + height <= area.Bottom;

    internal static bool Overlaps(Target t, Rect r) =>
        r.Right > t.X && r.Bottom > t.Y && r.Left < (long)t.X + t.Width && r.Top < (long)t.Y + t.Height;

    // Inspect only geometry above the target, never titles, pixels or owners of potential occluders.
    private static bool Obscured(Target t)
    {
        bool reached = false;
        EnumWindows((h, _) =>
        {
            if (h == t.Handle) { reached = true; return false; }
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            if (!GetWindowRect(h, out var r)) return false;
            if (!Overlaps(t, r)) return true;
            return DwmGetWindowAttribute(h, 14, out int hidden, 4) == 0 && hidden != 0;
        }, 0);
        return !reached;
    }

    // Client-only PW_RENDERFULLCONTENT. No desktop DC, screen copy or alternate source.
    public byte[]? Capture(Target target, CancellationToken token)
    {
        using var scope = new PhysicalPixels();
        var header = new BitmapHeader
        {
            Size = Marshal.SizeOf<BitmapHeader>(), Width = target.Width, Height = -target.Height,
            Planes = 1, Bits = 32
        };
        int length = checked(target.Width * target.Height * 4);
        nint dc = CreateCompatibleDC(0);
        if (dc == 0) return null;
        nint bitmap = 0, previous = 0;
        try
        {
            bitmap = CreateDIBSection(dc, ref header, 0, out var data, 0, 0);
            if (bitmap == 0 || data == 0) return null;
            previous = SelectObject(dc, bitmap);
            if (previous == 0 || previous == -1) return null;
            var bytes = new byte[length];
            Marshal.Copy(bytes, 0, data, length);
            token.ThrowIfCancellationRequested();
            // Recheck after allocating and clearing the DIB. Large buffers can take time.
            if (Inspect(target.Handle) is not { } current || current.Target != target ||
                current.Title != WindowFeed.AuthorizedTitle()) return null;
            token.ThrowIfCancellationRequested();
            if (!PrintWindow(target.Handle, dc, 3) || !GdiFlush()) return null;
            token.ThrowIfCancellationRequested();
            Marshal.Copy(data, bytes, 0, length);
            return bytes;
        }
        finally
        {
            if (previous != 0 && previous != -1) SelectObject(dc, previous);
            DeleteDC(dc);
            if (bitmap != 0) DeleteObject(bitmap);
        }
    }

    private sealed class PhysicalPixels : IDisposable
    {
        private readonly nint previous;
        internal PhysicalPixels()
        {
            previous = SetThreadDpiAwarenessContext(-4);
            if (previous == 0) throw new InvalidOperationException("dpi");
        }
        public void Dispose()
        {
            if (SetThreadDpiAwarenessContext(previous) == 0) throw new InvalidOperationException("dpi");
        }
    }
}
