using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Presentation;
using MahjongCodex.App.Runtime.Sessions;
using MahjongCodex.Desktop;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.History;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.App;

public partial class App
{
    // Called by the composition root only. No paths or service names from the CLI.
    internal static async Task ShowSyntheticAsync(string builtInRoot, ISyntheticDiscovery discovery,
        SessionServices services, Action<Guid, string, CancellationToken> started, CancellationToken token,
        string? settingsRoot = null)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(services.Connect);
        ArgumentNullException.ThrowIfNull(started);
        var settings = System.IO.Path.Combine(settingsRoot ?? AppContext.BaseDirectory, "config", "synthetic.json");
        _ = DesktopSettings.Load(settings);
        await using var session = new SyntheticSession(services, warmup: true);
        var display = new SyntheticDisplay(services.Clock);
        var desktop = session.AttachDisplay(settings, display);
        var bar = new SessionBar(builtInRoot, discovery, session, display);
        bar.Started += started;
        var commands = desktop.Commands with
        {
            ConfirmTarget = null, Stop = null, SelectHistory = new ChooseHistory(display)
        };
        var comparison = new ComparisonView(commands);
        var preferences = new SyntheticPreferences(commands);
        var home = new ReturnHome();
        var history = new HistoryView(commands with { DemoCommand = home });
        var panel = new MainPanelWindow(new(comparison, preferences, history, bar), commands)
        {
            Title = "Mahjong Codex · 合成联调", WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        home.Requested += panel.ShowAssistant;
        preferences.Home += panel.ShowAssistant;
        Current.MainWindow = panel;
        var window = new OverlayWindow(services.Clock) { Title = "Mahjong Codex · 合成模拟悬浮窗" };
        display.Overlay.Attach(window);
        panel.SourceInitialized += (_, _) => window.Owner = panel;
        panel.Loaded += (_, _) => FitWorkArea(panel);
        void Paint(DisplaySnapshot frame)
        {
            panel.Present(frame);
            comparison.Present(frame);
            preferences.Present(frame);
            history.Present(frame);
        }
        display.Changed += Paint;
        Paint(display.Current);
        panel.PreviewKeyDown += (_, e) =>
        {
            if (e.IsRepeat || Keyboard.Modifiers != ModifierKeys.None ||
                e.OriginalSource is TextBox or ComboBox { IsDropDownOpen: true }) return;
            e.Handled = display.Shortcut(e.Key == Key.Escape ? "Esc" : e.Key.ToString());
        };
        panel.Deactivated += async (_, _) => await bar.StopAsync("失焦已停止，请重新选择");
        var timer = new DispatcherTimer(DispatcherPriority.Input, panel.Dispatcher)
            { Interval = TimeSpan.FromMilliseconds(32) };
        timer.Tick += (_, _) => { desktop.Tick(); display.Tick(); };
        using var registration = token.Register(() => panel.Dispatcher.InvokeAsync(panel.Close));
        timer.Start();
        try { panel.ShowDialog(); }
        finally
        {
            timer.Stop();
            display.Changed -= Paint;
            await bar.StopAsync("已关闭");
            if (window.IsVisible) window.Close();
        }
    }

    private sealed class ReturnHome : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public event System.Action? Requested;
        public bool CanExecute(object? parameter) => parameter is "home";
        public void Execute(object? parameter) { if (CanExecute(parameter)) Requested?.Invoke(); }
    }

    private sealed class ChooseHistory(SyntheticDisplay display) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => parameter is HistoryKey;
        public void Execute(object? parameter)
        {
            if (parameter is HistoryKey key) display.Choose(key);
        }
    }
}
