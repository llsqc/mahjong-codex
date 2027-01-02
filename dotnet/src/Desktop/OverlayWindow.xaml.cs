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
        var text = presenter?.IsDemo != true && remaining > TimeSpan.Zero ? $"{Math.Ceiling(remaining.TotalSeconds * 10) / 10:F1} s" : "";
        if (text != ClockLabel.Text) ClockLabel.Text = text;
    }

    internal void Render(OverlayPresenter owner)
    {
        Dispatcher.VerifyAccess();
        Opacity = owner.Opacity;
        Countdown(owner.Remaining);
        if (through == owner.IsDemo) SetThrough(!owner.IsDemo);
        Display(owner.Expired ? null : owner.Panel, owner.Mode == DisplayMode.Detailed);
    }

    private void LoadFace(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.ContentControl { Content: null } host) return;
        var tile = new Theme.TileFace();
        tile.SetBinding(Theme.TileFace.TileProperty, nameof(OverlayPanel.Tile));
        host.Content = tile;
    }

    private void LayoutClick(object sender, RoutedEventArgs e) => presenter?.ToggleLayout();

    private void CloseClick(object sender, RoutedEventArgs e)
    {
        if (presenter?.IsDemo == true && presenter.Commands.DemoCommand is { } command &&
            command.CanExecute("overlay")) command.Execute("overlay");
        else if (presenter != null) presenter.Hide();
        else Model.Clear();
    }

    private static Visibility VisibleIf(bool show) => show ? Visibility.Visible : Visibility.Collapsed;

    private void Display(OverlayPanel? panel, bool detailed)
    {
        rendering = true;
        try
        {
            Card.DataContext = panel;
            timer.IsEnabled = Model.HasTurn || presenter?.Remaining > TimeSpan.Zero;
            if (panel == null)
            {
                if (IsVisible) Hide();
                return;
            }
            bool mini = panel.Primary == null;
            Width = Card.Width = mini ? (panel.Caption.Length <= 11 ? 187 : 275) : detailed ? 400 : 315;
            Card.Padding = mini ? new Thickness(13, 9, 13, 9) : new Thickness(17, 13, 17, 13);
            // Keep the end caps circular and shorter than half the status strip height.
            Card.CornerRadius = new CornerRadius(mini ? 14 : 16);
            Grip.BorderThickness = new Thickness(0, 0, 0, mini ? 0 : 1);
            Grip.Padding = new Thickness(0, 0, 0, mini ? 0 : 8);
            Switch.Visibility = VisibleIf(!mini && !panel.Response && presenter != null);
            Switch.Content = detailed ? "紧凑 ↙" : "详细 ↗";
            Body.Visibility = VisibleIf(!mini);
            Face.Visibility = VisibleIf(panel.Tile != null);
            Face.Width = detailed ? 48 : 35;
            Face.Height = detailed ? 68 : 50;
            Origin.Visibility = VisibleIf(!string.IsNullOrEmpty(panel.Attribution) &&
                (!panel.Response || presenter?.IsDemo != true));
            Headline.FontSize = panel.Response ? 14 : 19;
            CallReason.Visibility = VisibleIf(panel.Response || presenter == null);
            Options.Visibility = VisibleIf(panel.Response && (presenter?.IsDemo != true || panel.Attribution == null));
            Discard.Visibility = VisibleIf(!panel.Response);
            Warning.Visibility = VisibleIf(!string.IsNullOrEmpty(panel.Alert));
            Seats.Visibility = VisibleIf(panel.Three.Length == 3);
            Details.Visibility = VisibleIf(detailed && !panel.Response);
            Tray.Visibility = VisibleIf(panel.Outs.Length > 0);
            Labels.Visibility = VisibleIf(panel.Alternatives.Length > 0);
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
            Risks: p.Details, Comparison: p.Attribution) { Attribution = p.Attribution, Metrics = p.Details }, false);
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
        // Free windows use the monitor work area, never the main window's client coordinates.
        if (anchor == null && !dragged)
        {
            var main = Application.Current?.MainWindow;
            var mainHandle = main is { IsVisible: true } && main != this ? new WindowInteropHelper(main).Handle : 0;
            var bounds = default(RectPixels);
            if (mainHandle != 0) GetWindowRect(mainHandle, out bounds);
            p.X = OverlayBounds.Side(work.Left, work.Right, rect.Right - rect.Left,
                bounds.Left, bounds.Right, p.Dpi);
            p.Y = work.Bottom - (work.Bottom - work.Top) / 20 - (rect.Bottom - rect.Top);
        }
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

    private bool dragged;
    private void DragGrip(object sender, MouseButtonEventArgs e)
    {
        if (through || e.ButtonState != MouseButtonState.Pressed) return;
        dragged = true;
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
