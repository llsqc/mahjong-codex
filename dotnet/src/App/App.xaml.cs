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
            var clock = new MonotonicClock(TimeProvider.System);
            var overlay = new OverlayWindow(clock);
            var host = new OfflineHost(overlay.Model, clock, TimeProvider.System,
                () => throw new InvalidOperationException());
            var timer = new DispatcherTimer(DispatcherPriority.Input, Dispatcher)
                { Interval = TimeSpan.FromMilliseconds(16) };
            try
            {
                var file = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "MahjongCodex", "settings.json");
                var session = host.AttachDisplay(file);
                var commands = session.Commands;
                var comparison = new ComparisonView(commands);
                var preferences = new PreferencesView(commands);
                var history = new HistoryView(commands);
                var panel = new MainPanelWindow(new(comparison, preferences, history), commands);
                MainWindow = panel;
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
        catch (Exception)
        {
            code = 1;
            MessageBox.Show("初始化失败，已停止启动。", "启动自检");
        }
        finally { Shutdown(code); }
    }
}

public static class StartupPolicy
{
    public static string? Check(Architecture architecture) =>
        architecture == Architecture.X64 ? null : "仅支持 Windows x64。";

    // No live adapters are registered in this build. Preferences never authorize a target.
    public static SettingsViewModel Settings()
    {
        var settings = new SettingsViewModel(new DesktopSettings());
        foreach (var source in Enum.GetValues<TableSourceKind>()) settings.SetReady(source, false);
        return settings;
    }

    public static string Disabled(TableSourceKind source) => source == TableSourceKind.SteamVision
        ? "Steam 视觉尚未验证，采集和本地引擎已关闭。"
        : "网页接入尚未验证，日志读取和在线决策已关闭。";
}
