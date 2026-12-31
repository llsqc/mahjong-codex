using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using MahjongCodex.Domain;
using MahjongCodex.Desktop.Overlay;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.Desktop;

public partial class OverlayWindow : Window
{
    private const int ExStyle = -20, Transparent = 0x20, NoActivate = 0x08000000, ToolWindow = 0x80;
    private readonly DispatcherTimer timer;
    private nint handle;
    private OverlayPresenter? presenter;
    private bool rendering;
    internal void Connect(OverlayPresenter owner)
    {
        Dispatcher.VerifyAccess();
        if (presenter != null || Model.Closed || IsVisible) throw new InvalidOperationException();
        presenter = owner;
    }

    internal void Countdown(TimeSpan remaining)
    {
        var text = remaining > TimeSpan.Zero ? $"{Math.Ceiling(remaining.TotalSeconds * 10) / 10:F1} s" : "";
        if (text != ClockLabel.Text) ClockLabel.Text = text;
    }

    internal void Render(OverlayPresenter owner)
    {
        Dispatcher.VerifyAccess();
        Opacity = owner.Opacity;
        Countdown(owner.Remaining);
        Extra.Content = owner.Mode == DisplayMode.Detailed ? owner.ComparisonContent : null;
        Rows.Visibility = Extra.Content == null ? Visibility.Visible : Visibility.Collapsed;
        Display(owner.Panel, owner.Mode == DisplayMode.Detailed);
    }

    private void Display(OverlayPanel? panel, bool detailed)
    {
        rendering = true;
        try
        {
            Card.DataContext = panel;
            ((Theme.TileFace)Face.Content).Tile = panel?.Tile;
            timer.IsEnabled = Model.HasTurn || presenter?.Remaining > TimeSpan.Zero;
            if (panel == null)
            {
                if (IsVisible) Hide();
                return;
            }
            Width = Card.Width = detailed ? 540 : 390;
            Body.Visibility = panel.Primary == null ? Visibility.Collapsed : Visibility.Visible;
            Face.Visibility = panel.Tile == null ? Visibility.Collapsed : Visibility.Visible;
            Options.Visibility = panel.Options == null ? Visibility.Collapsed : Visibility.Visible;
            Risks.Visibility = panel.Risks == null ? Visibility.Collapsed : Visibility.Visible;
            Comparison.Visibility = string.IsNullOrWhiteSpace(panel.Comparison) ? Visibility.Collapsed : Visibility.Visible;
            if (!IsVisible) Show();
            Reposition();
        }
        finally { rendering = false; }
    }

    private bool through = true;
    private (int X, int Y, int Dpi)? anchor;
    private Vector offset = new(16, 16);
    public ShellViewModel Model { get; }

    public OverlayWindow(IClock clock)
    {
        InitializeComponent();
        Face.Content = new Theme.TileFace { Mark = Theme.TileMark.Primary };
        Model = new(clock, callback => Dispatcher.InvokeAsync(callback));
        DataContext = Model;
        Model.PropertyChanged += Refresh;
        timer = new DispatcherTimer(DispatcherPriority.Input, Dispatcher) { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += Tick;
        SizeChanged += (_, _) => Reposition();
        IsVisibleChanged += VisibilityChanged;
    }

    private void Tick(object? sender, EventArgs e)
    {
        Model.Expire();
        presenter?.Tick();
    }

    private void Refresh(object? sender, PropertyChangedEventArgs e)
    {
        if (presenter != null)
        {
            timer.IsEnabled = Model.HasTurn || presenter.Remaining > TimeSpan.Zero;
            return;
        }
        var p = Model.Panel;
        Display(p == null ? null : new(p.Context, p.Action, Summary: p.Reason,
            Risks: p.Details, Comparison: p.Attribution), false);
    }

    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible || rendering) return;
        presenter?.Hide();
        if (Model.HasTurn) Model.Clear();
    }

    protected override void OnClosed(EventArgs e)
    {
        timer.Stop();
        timer.Tick -= Tick;
        IsVisibleChanged -= VisibilityChanged;
        Model.PropertyChanged -= Refresh;
        presenter?.Close();
        Model.Dispose();
        handle = 0;
        base.OnClosed(e);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        handle = new WindowInteropHelper(this).Handle;
        SetThrough(through);
        Reposition();
    }

    public void SetThrough(bool enabled)
    {
        through = enabled;
        IsHitTestVisible = !enabled;
        if (handle == 0) return;
        int flags = GetWindowLongW(handle, ExStyle) | NoActivate | ToolWindow;
        SetWindowLongW(handle, ExStyle, enabled ? flags | Transparent : flags & ~Transparent);
        int actual = GetWindowLongW(handle, ExStyle);
        if ((actual & NoActivate) == 0 || ((actual & Transparent) != 0) != enabled)
        {
            presenter?.Hide();
            Model.Clear();
            throw new Win32Exception();
        }
    }

    // Native screen coordinates keep mixed-DPI monitor origins in physical pixels.
    public void Place(int x, int y, int dpi)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi);
        anchor = (x, y, dpi);
        Reposition();
    }

    private void Reposition()
    {
        if (handle == 0 || !GetWindowRect(handle, out var rect)) return;
        var p = anchor ?? (X: rect.Left, Y: rect.Top, Dpi: (int)GetDpiForWindow(handle));
        var monitor = MonitorFromPoint(new PointPixels(p.X, p.Y), 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(monitor, ref info) || p.Dpi <= 0) return;
        var work = info.Work;
        MaxWidth = (work.Right - work.Left) * 96.0 / p.Dpi;
        MaxHeight = (work.Bottom - work.Top) * 96.0 / p.Dpi;
        var delta = anchor == null ? default : offset;
        int x = OverlayBounds.Coordinate(p.X, delta.X, p.Dpi, rect.Right - rect.Left, work.Left, work.Right);
        int y = OverlayBounds.Coordinate(p.Y, delta.Y, p.Dpi, rect.Bottom - rect.Top, work.Top, work.Bottom);
        if ((x != rect.Left || y != rect.Top) && !SetWindowPos(handle, 0, x, y, 0, 0, 0x0015))
        {
            presenter?.Hide();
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
        Reposition();
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct PointPixels(int X, int Y);
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public RectPixels Monitor, Work; public int Flags; }
    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(PointPixels point, int flags);
    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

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
