using System.Runtime.InteropServices;
using System.Windows;
using MahjongCodex.Desktop;
using MahjongCodex.Domain;

namespace MahjongCodex.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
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
            var settings = StartupPolicy.Settings();
            var dialog = new SettingsWindow(settings);
            if (dialog.ShowDialog() == true && dialog.Selection is { } selected)
                MessageBox.Show(StartupPolicy.Disabled(selected.Source), "未启动牌局");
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
