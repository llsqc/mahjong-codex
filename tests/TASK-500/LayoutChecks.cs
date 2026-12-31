using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MahjongCodex.App.Batch23;
using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Domain;

internal static partial class Program
{
    // Measure the actual WPF controls at 168 DPI without changing system DPI or opening a window.
    private static void CheckLayout(ImmutableArray<DemoMatch> matches, IClock clock)
    {
        using var ui = new DemoController(matches, clock);
        ui.SelectMatch(5);
        var bar = new PlaybackBar(ui);
        VisualTreeHelper.SetRootDpi(bar, new DpiScale(1.75, 1.75));
        var panel = new PanelModel(new(Playback: bar), ui.Commands);
        bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        T Get<T>(string name) where T : FrameworkElement => (T)bar.FindName(name);
        var actions = Get<ScrollViewer>("Actions");
        var standard = Get<ScrollViewer>("Standard");
        var count = Get<TextBlock>("Count");
        var notice = Get<TextBlock>("Notice");
        var samples = 0;
        void Send(string command) => ui.Commands.DemoCommand!.Execute(command);
        void Sample(string state, bool active = false, bool ended = false)
        {
            foreach (var (width, height) in new[] { (1120, 760), (1440, 900), (960, 720), (1000, 0), (1020, 0), (1040, 0), (1080, 0), (1120, 760) })
            {
                panel.Resize(width);
                // A zero height marks an exact bar width probe between standard viewport sizes.
                var size = height == 0 ? new Size(width, 760) : new Size(panel.PageWidth, height);
                bar.Measure(size);
                bar.Arrange(new Rect(0, 0, size.Width, bar.DesiredSize.Height));
                bar.UpdateLayout();
                void Require(bool valid, string reason)
                {
                    if (!valid) throw new InvalidOperationException($"{width}x{height} {state}: {reason}");
                }
                void Fits(FrameworkElement element, FrameworkElement host)
                {
                    var x = element.TranslatePoint(default, host).X;
                    Require(element.Visibility == Visibility.Visible && element.ActualWidth > 0 &&
                        x >= -0.6 && x + element.ActualWidth <= host.ActualWidth + 0.6,
                        $"{element.Name}: {x:F2}+{element.ActualWidth:F2} outside {host.ActualWidth:F2}");
                }
                Require(actions.ScrollableWidth < 0.6, "actions scroll");
                Fits(Get<Button>(active ? "Pause" : "Start"), actions);
                Fits(Get<Button>(active ? "Stop" : "Recent"), actions);
                if (active) Fits(Get<TextBlock>("Running"), bar);
                else
                {
                    Fits(count, standard);
                    Require(standard.ScrollableWidth < 0.6, "timeline scroll");
                }
                if (notice.Visibility == Visibility.Visible) Fits(notice, actions);
                if (ended)
                {
                    Require(count.Text == "第 11 / 11 巡" && notice.Text == state, "wrong result");
                    Fits(Get<Button>("Review"), actions);
                    Require(DockPanel.GetDock(actions) == (width == 1440 ? Dock.Right : Dock.Top), "row layout");
                }
                samples++;
            }
        }
        Sample("initial");
        Send("recent");
        Sample("empty");
        Send("start");
        Sample("playing", true);
        Send("play");
        Sample("paused", true);
        Send("stop");
        Sample("stopped");
        foreach (var saved in new[] { true, false })
        {
            MatchBridge.Start = m => new Fake(m, saved: saved);
            Send("start");
            for (var i = 0; i < matches[5].Hands.Sum(h => h.Turns.Length); i++) ui.Tick();
            Sample(saved ? "已结束，已保存" : "已结束，未保存", ended: true);
            Send("review");
            Sample("review");
            ui.SelectMatch(0);
            Send("recent");
            Sample("reopened");
        }
        bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        Console.WriteLine($"PASS WPF {samples} layouts at 168 DPI, demo-06, 11/11 saved and unsaved");
    }
}
