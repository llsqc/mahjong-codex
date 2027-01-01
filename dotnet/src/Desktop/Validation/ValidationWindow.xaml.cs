using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MahjongCodex.Domain.Validation;

namespace MahjongCodex.Desktop;

public partial class ValidationWindow : Window
{
    private readonly IControl control;
    private readonly ValidationModel model = new();
    private bool changing;
    private volatile bool closed;
    private int pending;
    private bool commandFailed;

    public ValidationWindow(IControl control)
    {
        this.control = control ?? throw new ArgumentNullException(nameof(control));
        InitializeComponent();
        foreach (var (button, action) in new[] { (Detect, ActionId.Detect), (Start, ActionId.Start),
            (Pause, ActionId.Pause), (Resume, ActionId.Resume), (Stop, ActionId.Stop), (Emergency, ActionId.Emergency) })
            button.Click += (_, _) => Send(action);
        Targets.SelectionChanged += (_, _) => { if (!changing) SelectTarget(); };
        Regions.SelectionChanged += (_, _) => { if (!changing) ShowRegion(); };
        control.Changed += Update;
        Refresh();
    }

    private void Send(ActionId action)
    {
        if (closed) return;
        try
        {
            control.Execute(action, Math.Max(0, Targets.SelectedIndex));
            commandFailed = false;
            Refresh();
        }
        catch (Exception) { Fail(); }
    }

    // Collapse bursts. A delayed notification must never restore the image of a stopped session.
    private void Update(Status _)
    {
        if (closed || Interlocked.Exchange(ref pending, 1) != 0) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            Interlocked.Exchange(ref pending, 0);
            if (!closed && !commandFailed) Refresh();
        });
    }

    private void Fail()
    {
        commandFailed = true;
        Preview.Source = null;
        Empty.Text = "预览已清除";
        Detail.Text = "";
        PhaseText.Text = "操作异常";
        Message.Text = "请停止验证或重新检测";
        Start.IsEnabled = Pause.IsEnabled = Resume.IsEnabled = Regions.IsEnabled = false;
        Stop.IsEnabled = Detect.IsEnabled = true;
        model.Clear();
    }

    private void Refresh()
    {
        changing = true;
        try
        {
            var s = control.Current;
            var previous = model.TargetAt(Targets.SelectedIndex);
            var oldRegion = model.RegionAt(Regions.SelectedIndex)?.Region;
            var reset = !model.Choices.SequenceEqual(s.Choices) || model.Offline != s.Offline;
            model.Load(s);
            SourceText.Text = s.Offline ? "离线合成 · 未连接游戏" : "授权窗口 · 仅限所选目标";
            SourceText.Foreground = (Brush)FindResource(s.Offline ? "V31.Felt" : "V31.Red");
            if (reset || Targets.ItemsSource == null)
                Targets.ItemsSource = s.Choices.Length == 0 ? ["暂无目标"] :
                    s.Choices.Select((t, i) => $"目标 {i + 1:00}　{t.Width} × {t.Height}　·　位置 ({t.X}, {t.Y})").ToArray();
            var active = s.Phase is Phase.Waiting or Phase.Running or Phase.Paused;
            var selected = active || reset ? s.Selected : Targets.SelectedIndex;
            if (s.Choices.Length == 0) selected = 0;
            else if (selected < 0 || selected >= s.Choices.Length)
                selected = !active && s.Choices.Length == 1 ? 0 : -1;
            Targets.SelectedIndex = selected;
            Targets.IsEnabled = !active && s.Choices.Length > 1;
            Detect.IsEnabled = !active;
            Pause.IsEnabled = s.Phase is Phase.Waiting or Phase.Running;
            Resume.IsEnabled = s.Phase == Phase.Paused;
            Stop.IsEnabled = active || s.Phase == Phase.Fault;
            PhaseText.Text = model.PhaseLabel;
            PhaseText.Foreground = (Brush)FindResource(s.Phase == Phase.Fault ? "V31.Red" : "V31.Felt");
            Message.Text = s.Message;
            Frames.Text = s.Frames.ToString();
            Keys.Text = s.Keys.ToString();
            Faults.Text = s.Faults.ToString();
            Fps.Text = $"{s.Fps:0.0}";
            Latency.Text = s.LatencyMs.ToString();
            var events = s.Events.Length == 0 ? new[] { "暂无事件" } : s.Events;
            if (Events.ItemsSource is not string[] old || !old.SequenceEqual(events)) Events.ItemsSource = events;
            var names = model.RegionNames;
            if (Regions.ItemsSource is not string[] labels || !labels.SequenceEqual(names)) Regions.ItemsSource = names;
            Regions.SelectedIndex = previous == model.TargetAt(selected) && oldRegion != null ?
                1 + Array.FindIndex(model.Readings, r => r.Region == oldRegion) : 0;
            SelectTarget();
        }
        catch (Exception) { Fail(); }
        finally { changing = false; }
    }

    private void SelectTarget()
    {
        var t = model.TargetAt(Targets.SelectedIndex);
        EnvironmentText.Text = t == null ? "检测后自动读取客户区、显示器和缩放比例" :
            $"客户区 {t.Width} × {t.Height} px　·　显示器 {t.MonitorWidth} × {t.MonitorHeight} px　·　{t.Dpi} DPI（{t.Dpi / 96d:P0}）";
        Start.IsEnabled = t != null && model.CanStart;
        ShowRegion();
    }

    private void ShowRegion()
    {
        var source = model.ImageFor(Targets.SelectedIndex, Regions.SelectedIndex);
        Preview.Source = source;
        Empty.Text = source != null ? "" : model.HasImage ? "所选区域不可用" : "等待可用的脱敏画面";
        Regions.IsEnabled = model.HasImage && model.Readings.Length > 0;
        Detail.Text = source == null ? "" : model.RegionAt(Regions.SelectedIndex) is { } r ?
            $"置信度 {r.Confidence:P0}　·　{string.Join(" ", r.Values)}" : $"全图 · {model.Readings.Length} 个区域";
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        control.Changed -= Update;
        Preview.Source = null;
        model.Clear();
        try { control.Dispose(); }
        finally { base.OnClosed(e); }
    }
}
