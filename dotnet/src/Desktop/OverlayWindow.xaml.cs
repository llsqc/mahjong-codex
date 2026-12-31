using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop;

public partial class OverlayWindow : Window
{
    private const int ExStyle = -20, Transparent = 0x20, NoActivate = 0x08000000, ToolWindow = 0x80;
    private readonly DispatcherTimer timer;
    private nint handle;
    private bool through = true;
    private (int X, int Y, int Dpi)? anchor;
    private Vector offset = new(16, 16);
    public ShellViewModel Model { get; }

    public OverlayWindow(IClock clock)
    {
        InitializeComponent();
        Model = new(clock, callback => Dispatcher.InvokeAsync(callback));
        DataContext = Model;
        Model.PropertyChanged += Refresh;
        timer = new DispatcherTimer(DispatcherPriority.Input, Dispatcher) { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += Tick;
        IsVisibleChanged += VisibilityChanged;
    }

    private void Tick(object? sender, EventArgs e) => Model.Expire();

    private void Refresh(object? sender, PropertyChangedEventArgs e)
    {
        timer.IsEnabled = Model.HasTurn;
        if (Model.Panel == null)
        {
            if (IsVisible) Hide();
            return;
        }
        if (!IsVisible) Show();
    }

    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible && Model.Panel != null) Model.Clear();
    }

    protected override void OnClosed(EventArgs e)
    {
        timer.Stop();
        timer.Tick -= Tick;
        IsVisibleChanged -= VisibilityChanged;
        Model.PropertyChanged -= Refresh;
        Model.Dispose();
        handle = 0;
        base.OnClosed(e);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        handle = new WindowInteropHelper(this).Handle;
        SetThrough(through);
        if (anchor is { } p) Place(p.X, p.Y, p.Dpi);
    }

    public void SetThrough(bool enabled)
    {
        through = enabled;
        if (handle == 0) return;
        int flags = GetWindowLongW(handle, ExStyle) | NoActivate | ToolWindow;
        SetWindowLongW(handle, ExStyle, enabled ? flags | Transparent : flags & ~Transparent);
        int actual = GetWindowLongW(handle, ExStyle);
        if ((actual & NoActivate) == 0 || ((actual & Transparent) != 0) != enabled)
        {
            Model.Clear();
            throw new Win32Exception();
        }
    }

    // Native screen coordinates keep mixed-DPI monitor origins in physical pixels.
    public void Place(int x, int y, int dpi)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi);
        anchor = (x, y, dpi);
        if (handle != 0 && !SetWindowPos(handle, 0, x + (int)Math.Round(offset.X * dpi / 96),
                y + (int)Math.Round(offset.Y * dpi / 96), 0, 0, 0x0015)) // no size, z-order or activation
        {
            Model.Clear();
            throw new Win32Exception();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (through || e.ButtonState != MouseButtonState.Pressed) return;
        DragMove();
        if (handle != 0 && anchor is { } p && GetWindowRect(handle, out var rect))
            offset = new Vector(rect.Left - p.X, rect.Top - p.Y) * (96.0 / p.Dpi);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectPixels { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLongW(nint hwnd, int index, int value);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(nint hwnd, out RectPixels rect);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, int flags);
}
