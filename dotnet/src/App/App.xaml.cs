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
            var directory = Demo.DemoStartup.DirectoryFor(AppContext.BaseDirectory);
            if (directory is null)
            {
                await ShowAssistantAsync(null);
                return;
            }
            var matches = await Task.Run(() => Demo.DemoLibrary.LoadAsync(directory, CancellationToken.None));
            var demo = new Demo.DemoWindow(matches);
            MainWindow = demo;
            var busy = false;
            demo.OpenAssistantRequested += async (_, _) =>
            {
                if (busy) return;
                busy = true;
                try { await ShowAssistantAsync(demo); }
                catch (Exception) { MessageBox.Show("助手未能打开，仍可继续离线复盘。", "对局助手"); }
                finally { busy = false; }
            };
            demo.ShowDialog();
        }
        catch (Exception)
        {
            code = 1;
            MessageBox.Show("启动失败。请保留完整应用目录并检查 demo-v1 内的 20 份演示文件。", "启动自检");
        }
        finally { Shutdown(code); }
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
