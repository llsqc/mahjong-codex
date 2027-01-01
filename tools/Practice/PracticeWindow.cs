using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MahjongCodex.Desktop.Practice;
using MahjongCodex.Domain;
using MahjongCodex.Replay;
using MahjongCodex.WebStream.Discovery;
using static MahjongCodex.Practice.PracticeText;

namespace MahjongCodex.Practice;

public sealed partial class PracticeWindow : Window
{
    static SolidColorBrush Ink(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    static readonly Thickness Spacing = new(0, 3, 8, 3);
    readonly string home;
    readonly PracticeBoard board = new();
    readonly WrapPanel controls = new();
    readonly TextBlock info = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13 };
    readonly TextBlock caption = new() { FontSize = 15, FontWeight = FontWeights.SemiBold };
    readonly ProgressBar progress = new() { Height = 4, BorderThickness = new(0) };
    readonly CheckBox pin = new() { Content = "窗口置顶", VerticalAlignment = VerticalAlignment.Center };
    CancellationTokenSource? stop;
    bool closed, needsPaint;
    public bool ConsoleRequested { get; private set; }
    public Session? Current { get; private set; }
    public string Status => info.Text;
    public long? SavedSlot { get; private set; }
    public long Rows { get; private set; }
    public long Responses { get; private set; }

    static Button Button(string title, System.Action onClick, bool primary = false)
    {
        var button = new Button {
            Content = title, Padding = new(9,5,9,5), Margin = Spacing, MinHeight = 32,
            Cursor = Cursors.Hand, BorderThickness = new(0),
            Background = Ink(primary ? "#FFD17B" : "#DCF0E9"), Foreground = Ink("#102D30"),
            FontWeight = FontWeights.SemiBold
        };
        button.Click += (_,_) => onClick();
        return button;
    }

    static ComboBox Choice(int width) => new() {
        MinWidth = width, Margin = Spacing, Height = 32, VerticalContentAlignment = VerticalAlignment.Center
    };

    public PracticeWindow(string home)
    {
        this.home = home;
        Title = "MahjongCodex   ·   练习与复盘";
        Background = Ink("#0A2024");
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 14;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        MinWidth = 660; MinHeight = 515;
        Width = Math.Min(914, SystemParameters.WorkArea.Width);
        Height = Math.Min(630, SystemParameters.WorkArea.Height);
        UseLayoutRounding = true;
        var root = new DockPanel();
        Content = new Border { Background = Background, Padding = new(16,12,16,12), Child = root };
        var header = new DockPanel { Margin = new(3,2,4,13) };
        pin.Foreground = Ink("#D0E6DF");
        pin.Click += (_,_) => Topmost = pin.IsChecked == true;
        DockPanel.SetDock(pin,Dock.Right);
        header.Children.Add(pin);
        caption.Foreground = Ink("#FFE1A3");
        header.Children.Add(caption);
        DockPanel.SetDock(header,Dock.Top);
        root.Children.Add(header);
        var bottom = new StackPanel();
        DockPanel.SetDock(bottom,Dock.Bottom);
        progress.Foreground = Ink("#F1BD61");
        progress.Background = Ink("#28484B");
        bottom.Children.Add(progress);
        info.Foreground = Ink("#C9E3DF");
        info.Margin = new(2,10,0,7);
        bottom.Children.Add(info);
        bottom.Children.Add(controls);
        root.Children.Add(bottom);
        root.Children.Add(board);
        Closed += (_,_) => { closed = true; stop?.Cancel(); };
        StateChanged += (_,_) => {
            if (stop == null || WindowState != WindowState.Minimized) return;
            needsPaint = true;
            board.Present(PracticeFrames.Idle("同步中","更新牌面",""));
        };
        PreviewKeyDown += OnKey;
        Reset("四人 AI 练习", "选择练习或复盘", "仅限 Akagi 四人 AI 练习桌");
    }

    void Reset(string title, string action, string detail)
    {
        caption.Text = $"MahjongCodex     /     {title}";
        controls.Children.Clear();
        game = null;
        progress.Value = 0;
        board.Present(PracticeFrames.Idle("练习工具",action,detail));
        info.Text = "";
    }

    public void Lobby()
    {
        if (stop != null) return;
        Reset("四人 AI 练习", "准备练习", "确认练习桌与文件后连接    ·    开局前请等待提示");
        board.Present(new(false, "牌面示例", "未连接", "只读模式",
            ["2m","3m","4m","5p","6p","7p","2s","3s","4s","5s","6s","7s","1z","3z"],
            13,-1,-1,"准备练习",PracticeBrowser.Enabled ? "独立引擎无需选择日志，等待连接后再发牌" : "选择本次会话并确认连接，看到等待开局后再发牌",["4p"]));
        var format = Choice(108);
        format.Items.Add("四人东风"); format.Items.Add("四人半庄"); format.SelectedIndex = 0;
        var source = Choice(236);
        var candidates = new List<PracticeSource>();
        void Refresh()
        {
            candidates.Clear(); source.Items.Clear();
            try
            {
                var setup = AkagiSetup.Load(home);
                if (!setup.Discover) { info.Text = "自动发现已关闭，可手动选文件。"; return; }
                candidates.AddRange(setup.Sessions(home).Take(10));
                foreach (var c in candidates)
                    source.Items.Add(new ComboBoxItem { Content =
                        $"{Path.GetFileName(Path.GetDirectoryName(c.Path))}   {c.LastWriteUtc.ToLocalTime():HH:mm:ss}", ToolTip = c.Path });
                if (candidates.Count > 0 && (candidates.Count == 1 || candidates[0].LastWriteUtc > candidates[1].LastWriteUtc))
                    source.SelectedIndex = 0;
                info.Text = candidates.Count == 0 ? "未发现会话。可手动选文件，或进入文字菜单配置 Akagi。" :
                    "按最近写入时间排列。请确认本次练习桌，连接后再发牌。";
            }
            catch (Exception ex) when (Expected(ex)) { info.Text = "无法自动发现。请手动选文件或检查 Akagi 路径。"; }
        }
        void Confirm(PracticeSource? selected, string path)
        {
            var mode = format.SelectedIndex == 0 ? "east_only" : "hanchan";
            var choice = MessageBox.Show(this, $"{Mode(mode)} AI 练习桌\n{path}\n\n只读新追加的一场，在本机记录手牌、参考、时延与点数。\n\n是：启用 Codex。将本人手牌、公开牌局、合法动作、计算事实和 Akagi 参考发给 Codex，消耗当前订阅额度。每个有效决策最多一次。\n否：仅连接 Akagi。\n取消：不连接。",
                "本场是否使用 Codex 联合分析？", MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
            if (choice is MessageBoxResult.Yes or MessageBoxResult.No)
                _ = RunAsync(selected,path,mode,choice == MessageBoxResult.Yes ? JointAnalysis.Connect : null);
        }
        controls.Children.Add(format);
        if (PracticeBrowser.Enabled) controls.Children.Add(Button("独立引擎开桌",() => {
            var mode=format.SelectedIndex==0?"east_only":"hanchan";
            var choice=MessageBox.Show(this,$"{Mode(mode)} · 仅限本人四人 AI 练习桌。将打开专用雀魂网页，临时观察牌局展示动作，使用本地 Akagi 模型。不代打，不读旧日志。停止时关闭专用窗口。\n\n是：本场启用 Codex，发送本人手牌、公开局面、合法动作、计算事实与模型参考，消耗订阅额度。\n否：仅使用本地模型。取消：不开桌。",
                "独立引擎 · 本场是否启用 Codex？",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
            if(choice is MessageBoxResult.Yes or MessageBoxResult.No)
                _=RunAsync(null,"",mode,choice==MessageBoxResult.Yes ? JointAnalysis.Connect : null);
        },true));
        controls.Children.Add(source);
        controls.Children.Add(Button("刷新",Refresh));
        controls.Children.Add(Button("连接练习桌",() => {
            if (source.SelectedIndex < 0) { info.Text = "请明确选择一个会话，或手动选文件。"; return; }
            var c = candidates[source.SelectedIndex];
            Confirm(c,c.Path);
        },true));
        controls.Children.Add(Button("选文件",() => {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Akagi|inspector.jsonl", CheckFileExists = true };
            if (dialog.ShowDialog(this) == true) Confirm(null,dialog.FileName);
        }));
        controls.Children.Add(Button("我的复盘",() => History()));
        controls.Children.Add(Button("文字菜单",() => { ConsoleRequested = true; Close(); }));
        if (PracticeBrowser.Enabled)
            info.Text="选赛制后点独立引擎开桌。使用完整 Akagi 备用时再点刷新。";
        else Refresh();
    }

    static bool Expected(Exception e) => e is IOException or UnauthorizedAccessException or ArgumentException
        or InvalidDataException or InvalidOperationException or FormatException or OverflowException
        or System.Text.Json.JsonException or System.ComponentModel.Win32Exception or OperationCanceledException;

    public static bool Open(string home)
    {
        bool menu = false;
        Exception? error = null;
        var ui = new Thread(() => {
            try {
                var window = new PracticeWindow(home);
                window.Lobby();
                window.ShowDialog();
                menu = window.ConsoleRequested;
            } catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start(); ui.Join();
        if (error != null) { Console.Error.WriteLine("图形窗口不可用，已返回文字菜单。"); return true; }
        return menu;
    }

    public Task MonitorAsync(PracticeSource source, string format) => RunAsync(source,source.Path,format);

    async Task RunAsync(PracticeSource? source, string path, string format, Func<IClock,JointAnalysis>? analyze = null)
    {
        Dispatcher.VerifyAccess();
        if (stop != null || closed || !IsVisible || format is not ("east_only" or "hanchan")) return;
        using var cancel = new CancellationTokenSource(TimeSpan.FromHours(2));
        stop = cancel;
        SavedSlot = null;
        Rows = Responses = 0;
        Reset(Mode(format), "正在连接", "仅读取新开的一场");
        controls.Children.Add(Button("停止本场",cancel.Cancel));
        long? saved = null;
        string outcome = "本场结束，无本人舍牌";
        bool closing = false;
        void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            closing = true;
            e.Cancel = true;
            cancel.Cancel();
        }
        Closing += OnClosing;
        var clock = new MonotonicClock(TimeProvider.System);
        try
        {
            bool core=path.Length==0;
            string? executable=core ? PracticeBrowser.Worker(home) : null;
            using var joint = analyze?.Invoke(clock);
            if (joint != null)
            {
                info.Text = "正在检查 Codex 订阅与隔离环境，请等待就绪后再发牌。";
                await joint.WarmAsync(cancel.Token);
                caption.Text = $"MahjongCodex     /     {Mode(format)} · Codex 联合分析";
            }
            if(core)
            {
                info.Text="请在专用网页登录，等待连接成功后再开始四人 AI 练习。";
                caption.Text=$"MahjongCodex     /     {Mode(format)} · 独立引擎"+(joint==null?"":" + Codex");
            }
            await using var s=core ? new Session(await PracticeBrowser.Open(home,cancel.Token),executable!,format,clock) :
                source==null ? new Session(path,format,home,clock) : new Session(source,format,home,clock);
            string? previousStatus = null;
            Current = s;
            needsPaint = true;
            while (!s.Finished)
            {
                var cycle = clock.Now;
                await s.Poll(cancel.Token);
                Rows = s.Rows;
                Responses = s.Responses;
                if (s.Finished) break;
                joint?.Tick(s);
                string? status=s.ModelStatus.Length>0 ? s.ModelStatus : joint?.Status;
                if (previousStatus != status) needsPaint = true;
                previousStatus = status;
                if (WindowState == WindowState.Minimized) needsPaint = true;
                else if (s.TakeUpdate() || needsPaint)
                {
                    needsPaint = false;
                    long start = Stopwatch.GetTimestamp();
                    var frame = PracticeFrames.Live(s,joint);
                    board.Present(frame);
                    double prepare = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    info.Text = (s.CheckpointFailed ? "检查点写入失败 · " : "") + $"已读 {s.Rows} 条   ·   响应 {s.Responses} 条   ·   本批读取 {s.ReadMs:F1} ms   ·   处理 {s.ProcessMs:F1} ms   ·   准备牌面 {prepare:F1} ms";
                    if (status != null) info.Text = (s.CheckpointFailed ? "检查点写入失败 · " : "") + status;
                    else if (core) info.Text="独立引擎 · 本地 Akagi · 不调用 Codex";
                    if (s.Flow.Suggestion != null && joint?.Thinking != true)
                    {
                        await Dispatcher.Yield(DispatcherPriority.Loaded);
                        if (!needsPaint && !cancel.IsCancellationRequested && IsVisible && WindowState != WindowState.Minimized &&
                            board.IsVisible && board.ActualWidth > 0 && board.ActualHeight > 0)
                            s.MarkDisplayed();
                    }
                }
                // A busy layout must not add a second full poll interval.
                var remaining = s.PollDelayMs - (clock.Now - cycle).TotalMilliseconds;
                await Task.Delay(Math.Max(1,(int)Math.Ceiling(remaining)),cancel.Token);
            }
            if(core) outcome="独立引擎本场已结束";
            saved = SavedSlot = s.Slot;
        }
        catch (IOException e) when (e.Message=="core_missing")
        {
            outcome="本地引擎缺失或校验失败";
        }
        catch (Exception e) when (path.Length==0 && (Expected(e) || e is System.Net.WebSockets.WebSocketException
            or System.Net.Http.HttpRequestException or KeyNotFoundException or System.Security.Cryptography.CryptographicException))
        {
            outcome=cancel.IsCancellationRequested ? "独立引擎已停止" : "专用网页未就绪或动作失同步，已停止";
        }
        catch (IOException e) when (e.Message=="codex_missing")
        {
            outcome = "未找到本机 Codex 桌面客户端，请核对安装";
        }
        catch (MahjongCodex.Codex.CodexFailure e)
        {
            outcome = $"Codex 预检失败（{e.Code}），未开始联合分析";
        }
        catch (Exception e) when (Expected(e))
        {
            outcome = e is OperationCanceledException ? "已停止或超时，未完成记录请查 pending" :
                "连接已停止，请查 pending 和原日志";
        }
        finally
        {
            Closing -= OnClosing;
            stop = null;
            Current = null;
            board.Present(PracticeFrames.Idle("已停止",outcome,""));
        }
        if (closing) { Close(); return; }
        if (saved != null) History(saved);
        else
        {
            Reset(Mode(format),outcome,"请从下一场重新连接");
            controls.Children.Add(Button("返回首页",Lobby,true));
        }
    }
}
