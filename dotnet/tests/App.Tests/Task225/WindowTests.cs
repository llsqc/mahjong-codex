using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Discovery;
using MahjongCodex.App.Runtime.Presentation;
using MahjongCodex.Desktop;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.App.Tests.Task225;

public sealed class WindowTests
{
    [Fact]
    public async Task SelectedLogThroughOwnedWindows()
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Dispatcher.UnhandledException += (_, e) =>
                {
                    e.Handled = true;
                    result.TrySetException(e.Exception);
                    app.Shutdown();
                };
                app.Dispatcher.InvokeAsync(async () =>
                {
                    try { await Exercise(app); }
                    catch (Exception ex) { result.TrySetException(ex); }
                    finally { app.Shutdown(); }
                });
                app.Run();
                result.TrySetResult();
            }
            catch (Exception ex) { result.TrySetException(ex); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await result.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(thread.Join(3000));
    }

    private static async Task Exercise(Application app)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir.Name != "dotnet") dir = dir.Parent!;
        var home = Path.Combine(dir.Parent!.FullName, "scratch", "Task225", Guid.NewGuid().ToString("N"));
        var root = Path.Combine(home, "logs");
        var file = Path.Combine(Directory.CreateDirectory(Path.Combine(root, "synthetic")).FullName, "inspector.jsonl");
        var rows = Fixtures.Load()["match.repeated_east_only"].Input.GetProperty("rows").EnumerateArray()
            .Select(r => JsonSerializer.Serialize(r.GetProperty("data")) + "\n").ToArray();
        File.WriteAllText(file, rows[0] + rows[1]);
        var peer = new Transport();
        var peers = new List<Transport>();
        var services = new SessionServices(new ManualClock(), TimeProvider.System, () =>
        {
            var next = peers.Count == 0 ? peer : new Transport();
            peers.Add(next);
            return next;
        });
        var generations = new List<CancellationToken>();
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        Action<Guid, string, CancellationToken> producer = (_, _, token) =>
        {
            generations.Add(token);
            started.TrySetResult(token);
        };
        var entry = typeof(App).GetMethod("ShowSyntheticAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        var drive = app.Dispatcher.InvokeAsync(async () =>
        {
            var panel = Assert.IsType<MainPanelWindow>(app.MainWindow);
            try
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                async Task Wait(Func<bool> ready)
                {
                    while (!ready()) await Task.Delay(30, limit.Token);
                }
                var model = Assert.IsType<PanelModel>(panel.DataContext);
                var bar = Assert.IsAssignableFrom<UserControl>(model.Slots.Playback);
                var tabs = (TabControl)panel.FindName("Surface");
                var list = (ComboBox)bar.FindName("Choices");
                Button Find(string name) => (Button)bar.FindName(name);
                void Click(string name)
                {
                    Assert.True(Find(name).IsEnabled);
                    Find(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                Assert.Equal(0, tabs.SelectedIndex);
                Assert.False(Find("Start").IsEnabled);
                Click("Refresh");
                await Wait(() => list.Items.Count == 1);
                Assert.Equal(-1, list.SelectedIndex);
                list.SelectedIndex = 0;
                Click("Start");
                var lifetime = await started.Task.WaitAsync(limit.Token);
                File.AppendAllText(file, rows[2] + rows[3]);
                await Wait(() => model.Reason != null);
                Assert.Equal(1, peer.Turns);
                Assert.StartsWith("合成会话", Assert.IsType<LogCandidate>(list.SelectedItem).Label);
                Assert.False(list.IsEnabled);
                await Wait(() => model.Metrics.Contains("向听数"));
                var overlay = Assert.Single(panel.OwnedWindows.OfType<OverlayWindow>());
                Assert.True(overlay.IsVisible);
                await Capture(panel, "home");
                await Capture(overlay, "float");
                void KeyPress(Key key)
                {
                    var press = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(panel)!, 0, key)
                        { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                    panel.RaiseEvent(press);
                    Assert.True(press.Handled);
                }
                KeyPress(Key.V);
                await Capture(overlay, "compact");
                Assert.InRange(overlay.Width, 314.5, 315.5);
                KeyPress(Key.V);
                Assert.InRange(overlay.Width, 399.5, 400.5);
                tabs.SelectedIndex = 1;
                await Capture(panel, "history");
                tabs.SelectedIndex = 2;
                await Capture(panel, "settings");
                var prefs = Assert.IsAssignableFrom<UserControl>(model.Slots.Preferences);
                ((ComboBox)prefs.FindName("LayoutChoice")).SelectedIndex = 1;
                ((Button)prefs.FindName("Apply")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(0, tabs.SelectedIndex);
                Assert.True(File.Exists(Path.Combine(home, "config", "synthetic.json")));
                Assert.False(File.Exists(Path.Combine(home, "config", "demo.json")));
                async Task Resize(double width, double height, string name)
                {
                    var client = (FrameworkElement)panel.Content;
                    panel.Width = width + panel.ActualWidth - client.ActualWidth;
                    panel.Height = height + panel.ActualHeight - client.ActualHeight;
                    await Task.Delay(100);
                    await Capture(panel, name);
                }
                await Resize(1120, 760, "small");
                await Resize(820, 850, "narrow");
                File.AppendAllText(file, rows[4]);
                await Wait(() => !model.HasTurn && model.HasPosition);
                await Capture(overlay, "other");
                KeyPress(Key.Escape);
                Assert.False(overlay.IsVisible);
                Click("Stop");
                await Wait(() => lifetime.IsCancellationRequested && Find("Refresh").IsEnabled);
                Assert.False(model.HasPosition);
                Assert.False(overlay.IsVisible);
                Assert.Empty(list.Items);
                async Task Restart(int count)
                {
                    Click("Refresh");
                    await Wait(() => list.Items.Count == 1);
                    list.SelectedIndex = 0;
                    Click("Start");
                    await Wait(() => generations.Count == count);
                    Assert.False(generations[^1].IsCancellationRequested);
                }
                await Restart(2);
                File.WriteAllText(file, "");
                await Wait(() => generations[1].IsCancellationRequested && Find("Refresh").IsEnabled);
                Assert.Empty(list.Items);
                File.WriteAllText(file, rows[0] + rows[1]);
                await Restart(3);
                typeof(Window).GetMethod("OnDeactivated", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(panel, [EventArgs.Empty]);
                await Wait(() => generations[2].IsCancellationRequested && Find("Refresh").IsEnabled);
                await Restart(4);
            }
            finally { panel.Close(); }
        }, DispatcherPriority.ApplicationIdle).Task.Unwrap();
        var show = (Task)entry.Invoke(null, [root, new SyntheticDiscovery(), services, producer, CancellationToken.None, home])!;
        await show;
        await drive;
        // Separate, explicitly synthetic projections for states absent from the log.
        var clock = new ManualClock();
        var window = new OverlayWindow(clock);
        try
        {
            var sink = new SyntheticDisplay(clock);
            sink.Overlay.Attach(window);
            sink.Select();
            sink.Present(DisplayTests.Live);
            await Capture(window, "ordinary");
            sink.Present(DisplayTests.Live with { Position = DisplayTests.Position("null,true,null,null") });
            await Capture(window, "riichi");
            var call = DisplayTests.Call();
            var response = call.Turn!;
            sink.Present(call with { Sequence = 3, Turn = response with
            {
                Key = response.Key with { DecisionId = "web-1/1/3" }, Primary = null
            }});
            await Capture(window, "call");
        }
        finally { window.Close(); }
        Assert.Empty(app.Windows.Cast<Window>());
        Assert.Equal(4, generations.Count);
        Assert.All(generations, t => Assert.True(t.IsCancellationRequested));
        Assert.All(peers, p => Assert.True(p.Stopped.Task.IsCompleted));
    }

    // Render only this fixture's visible WPF client, never the surrounding desktop.
    private static async Task Capture(Window window, string name)
    {
        Assert.True(window.IsVisible);
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
        if (Environment.GetEnvironmentVariable("TASK225_SCREEN") != "1") return;
        var content = (FrameworkElement)window.Content;
        var dpi = VisualTreeHelper.GetDpi(content);
        var image = new RenderTargetBitmap((int)Math.Round(content.ActualWidth * dpi.DpiScaleX),
            (int)Math.Round(content.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        image.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir.Name != "dotnet") dir = dir.Parent!;
        var path = Directory.CreateDirectory(Path.Combine(dir.Parent!.FullName, "scratch", "Task225", "screens"));
        using var stream = File.Create(Path.Combine(path.FullName, $"{name}-{dpi.PixelsPerInchX}.png"));
        encoder.Save(stream);
    }
}
