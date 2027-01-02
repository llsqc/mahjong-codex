using MahjongCodex.App.Runtime.Modes;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.History;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop;
using MahjongCodex.Domain;

namespace MahjongCodex.App;

public partial class App : Application
{
    // The packaged entry point must not depend on a local worker or a Chrome extension.
#if AKAGI_LOG_CLIENT
    internal static bool LogClient => true;
#else
    internal static bool LogClient => false;
#endif

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var code = 0;
        try
        {
            if (StartupPolicy.Check(RuntimeInformation.ProcessArchitecture) is { } problem)
            {
                MessageBox.Show(problem, "启动自检");
                code = 1;
                return;
            }
            if (e.Args.Length == 0 && LogClient)
            {
                var client = new Unified.ClientPages(AppContext.BaseDirectory);
                MainWindow = client.Window;
                client.Window.Loaded += (_, _) => FitWorkArea(client.Window);
                client.Window.ShowDialog();
                return;
            }
            Func<CancellationToken, Task>? synthetic = null;
            if (e.Args is ["--synthetic-log"]) ConfigureSynthetic(ref synthetic);
            var mode = await StartupRouter.RunAsync(AppContext.BaseDirectory, e.Args,
                async (directory, token) =>
                {
                    var matches = await Task.Run(() => Demo.DemoLibrary.LoadAsync(directory, token), token);
                    Batch23.MatchComposition.Configure(AppContext.BaseDirectory);
                    ShowPlayback(matches);
                }, () => ShowAssistantAsync(null), synthetic, token: CancellationToken.None);
            if (mode is StartupMode.Unavailable or StartupMode.InvalidArguments)
            {
                code = 1;
                MessageBox.Show(mode == StartupMode.Unavailable
                    ? "合成日志联调尚未装配。请不带参数启动。"
                    : "不支持此启动参数。请不带参数启动。", "启动自检");
            }
        }
        catch (SettingsException)
        {
            code = 1;
            MessageBox.Show(e.Args is ["--synthetic-log"]
                ? "联调配置无法读取，请检查 config/synthetic.json。"
                : "请解压到可写目录并检查 config/demo.json。可先备份该文件并将其改名，再重新启动。", "便携设置");
        }
        catch (Exception)
        {
            code = 1;
            MessageBox.Show(e.Args is ["--synthetic-log"]
                ? "合成联调启动失败，请检查独立配置和合成库。"
                : LogClient
                    ? "启动失败，请检查本机应用目录、运行时与文件权限。"
                    : "启动失败。请保留完整应用目录并检查 demo-v1 内的 20 份演示文件。", "启动自检");
        }
        finally { Shutdown(code); }
    }

    // TASK-227 supplies the built-in producer and simulated client here.
    static partial void ConfigureSynthetic(ref Func<CancellationToken, Task>? entry);

    private void ShowPlayback(System.Collections.Immutable.ImmutableArray<Demo.DemoMatch> matches)
    {
        var clock = new MonotonicClock(TimeProvider.System);
        using var demo = new IntegratedDemo.DemoController(matches, clock);
        StartupPolicy.ConfigureDemo(demo, AppContext.BaseDirectory);
        var comparison = new ComparisonView(demo.Commands);
        var preferences = new PreferencesView(demo.Commands);
        var history = new HistoryView(demo.Commands);
        var panel = new MainPanelWindow(new(comparison, preferences, history,
            new IntegratedDemo.PlaybackBar(demo)), demo.Commands);
        MainWindow = panel;
        var window = new OverlayWindow(clock) { Title = "Mahjong Codex · 离线悬浮窗" };
        var overlay = new Desktop.Overlay.OverlayPresenter(demo.Commands, clock);
        overlay.Attach(window);
        overlay.Hide();
        void Paint()
        {
            var current = IntegratedDemo.Preview.ForPanel(demo.Current, clock.Now);
            panel.Present(current);
            comparison.Present(current);
            preferences.Present(current);
            history.Present(demo.Current);
            if (!overlay.Hidden) overlay.Present(current);
        }
        void Toggle()
        {
            overlay.ToggleVisibility();
            if (!overlay.Hidden) overlay.Present(IntegratedDemo.Preview.ForPanel(demo.Current, clock.Now));
        }

        demo.HomeRequested += (_, _) => panel.ShowAssistant();
        demo.OverlayRequested += (_, _) => Toggle();
        demo.Changed += (_, _) => Paint();
        panel.PreviewKeyDown += (_, e) =>
        {
            if (e.IsRepeat || System.Windows.Input.Keyboard.Modifiers != System.Windows.Input.ModifierKeys.None ||
                e.OriginalSource is System.Windows.Controls.TextBox or System.Windows.Controls.ComboBox) return;
            var key = e.Key == System.Windows.Input.Key.Escape ? "Esc" : e.Key.ToString();
            var prefs = demo.Current.Preferences;
            if (key == prefs?.ToggleLayoutKey)
            {
                if (overlay.Hidden) Toggle();
                else overlay.ToggleLayout();
            }
            else if (key == prefs?.ToggleVisibilityKey) Toggle();
            else if (key == prefs?.HideKey) overlay.Hide();
            else return;
            e.Handled = true;
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) => { demo.Tick(); };
        panel.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        panel.SourceInitialized += (_, _) =>
        {
            window.Owner = panel;
        };
        panel.Loaded += (_, _) => FitWorkArea(panel);
        Paint();
        timer.Start();
        try { panel.ShowDialog(); }
        finally { timer.Stop(); if (window.IsVisible) window.Close(); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorData { public int Size; public Bounds Monitor, Work; public int Flags; }
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorData data);

    private static void FitWorkArea(Window panel)
    {
        var info = new MonitorData { Size = Marshal.SizeOf<MonitorData>() };
        var hwnd = new System.Windows.Interop.WindowInteropHelper(panel).Handle;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(panel);
        var work = SystemParameters.WorkArea;
        if (GetMonitorInfoW(MonitorFromWindow(hwnd, 2), ref info))
            work = new Rect(info.Work.Left / dpi.DpiScaleX, info.Work.Top / dpi.DpiScaleY,
                (info.Work.Right - info.Work.Left) / dpi.DpiScaleX, (info.Work.Bottom - info.Work.Top) / dpi.DpiScaleY);
        var client = (FrameworkElement)panel.Content;
        var width = Math.Min(work.Width, 1440 + panel.ActualWidth - client.ActualWidth);
        var height = Math.Min(work.Height, 900 + panel.ActualHeight - client.ActualHeight);
        panel.Width = width;
        panel.Height = height;
        panel.Left = work.Left + (work.Width - width) / 2;
        panel.Top = work.Top + (work.Height - height) / 2;
    }

    private async Task ShowAssistantAsync(Window? owner)
    {
        var clock = new MonotonicClock(TimeProvider.System);
        var overlay = new OverlayWindow(clock);
        var host = new OfflineHost(overlay.Model, clock, TimeProvider.System,
            () => throw new InvalidOperationException());
        var timer = new DispatcherTimer(DispatcherPriority.Input, Dispatcher)
            { Interval = TimeSpan.FromMilliseconds(16) };
        try
        {
            var file = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                owner == null ? "MahjongCodex" : "MahjongCodex.Demo", "settings.json");
            var session = host.AttachDisplay(file);
            var commands = session.Commands;
            var comparison = new ComparisonView(commands);
            var preferences = new PreferencesView(commands);
            var history = new HistoryView(commands);
            var panel = new MainPanelWindow(new(comparison, preferences, history), commands);
            if (owner == null) MainWindow = panel;
            else panel.Owner = owner;
            session.Overlay.ComparisonContent = new ComparisonView(commands);
            session.Overlay.Attach(overlay);
            session.Attach(panel, comparison, preferences, history);
            timer.Tick += (_, _) => session.Tick();
            timer.Start();
            panel.ShowDialog();
        }
        finally
        {
            timer.Stop();
            await host.DisposeAsync();
            overlay.Close();
        }
    }
}

public static class StartupPolicy
{
    public static string? DemoDirectory(string root)
    {
        var directory = Demo.DemoStartup.DirectoryFor(root);
        if (directory == null && IntegratedDemo.PortablePreferences.Enabled(root))
            throw new System.IO.DirectoryNotFoundException("demo-v1");
        return directory;
    }

    public static void ConfigureDemo(IntegratedDemo.DemoController demo, string root)
    {
        if (!IntegratedDemo.PortablePreferences.Enabled(root)) return;
        var store = new IntegratedDemo.PortablePreferences(root);
        demo.SetPreferences(store.LoadOrCreate());
        demo.PersistPreferences = store.Save;
    }

    public static string? Check(Architecture architecture) =>
        architecture == Architecture.X64 ? null : "仅支持 Windows x64。";

    // No live adapters are registered in this build. Preferences never authorize a target.
    public static SettingsViewModel Settings()
    {
        var settings = new SettingsViewModel(new DesktopSettings());
        // The legacy selector only has two sources. Direct sessions require explicit consent in PracticePane.
        settings.SetReady(TableSourceKind.SteamVision, false);
        settings.SetReady(TableSourceKind.AkagiLog, false);
        return settings;
    }

    public static string Disabled(TableSourceKind source) => source == TableSourceKind.SteamVision
        ? "Steam 视觉尚未验证，采集和本地引擎已关闭。"
        : "网页接入尚未验证，日志读取和在线决策已关闭。";
}
