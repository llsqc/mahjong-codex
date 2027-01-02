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

public sealed partial class PracticePane : UserControl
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
    public string Status =>
#if UNIFIED
        analysisStatus ??
#endif
        info.Text;
    public long? SavedSlot { get; private set; }
    public long Rows { get; private set; }
    public long Responses { get; private set; }

    Button Button(string title, System.Action onClick, bool primary = false)
    {
        var button = new Button {
            Content = title, Padding = new(9,5,9,5), Margin = Spacing, MinHeight = 32,
            Cursor = Cursors.Hand, BorderThickness = new(0),
            Background = Ink(primary ? "#FFD17B" : "#DCF0E9"), Foreground = Ink("#102D30"),
            FontWeight = FontWeights.SemiBold
        };
#if UNIFIED
        if(desk!=null)
        {
            button.ClearValue(BackgroundProperty);
            button.ClearValue(ForegroundProperty);
            button.ClearValue(BorderThicknessProperty);
            button.Style=(Style)owner.FindResource(primary ? "V31.Button":"V31.SecondaryButton");
            button.MinHeight=40;
            button.Padding=new(16,7,16,7);
        }
#endif
        button.Click += (_,_) => onClick();
        return button;
    }

    static ComboBox Choice(int width) => new() {
        MinWidth = width, Margin = Spacing, Height = 32, VerticalContentAlignment = VerticalAlignment.Center
    };

    readonly Window owner;
    public bool Busy => stop!=null;
    public event System.Action? BusyChanged;
    public System.Action<long?>? ReviewRequested { get; init; }
    public System.Action? HomeRequested { get; init; }

    public PracticePane(string home, Window owner)
    {
        this.home = home;
        this.owner = owner;

        Background = Ink("#0A2024");
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 14;
        UseLayoutRounding = true;
        var root = new DockPanel();
        Content = new Border { Background = Background, Padding = new(16,12,16,12), Child = root };
        var header = new DockPanel { Margin = new(3,2,4,13) };
        pin.Foreground = Ink("#D0E6DF");
        pin.Click += (_,_) => owner.Topmost = pin.IsChecked == true;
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
#if UNIFIED
        if(owner is MahjongCodex.Desktop.MainPanel.MainPanelWindow) BuildDesk();
#endif
        owner.Closed += (_,_) => { closed = true; stop?.Cancel(); };
        owner.StateChanged += (_,_) => {
            if (stop == null) return;
            if(owner.WindowState != WindowState.Minimized) { needsPaint=true; return; }
            needsPaint = true;
#if UNIFIED
            expiry.Stop();
            unmarked=null;
            Publish?.Invoke(new());
            if(desk!=null) { caption.Text="同步中"; info.Text=""; CloseBrief(); analysisStatus=null; }
            restored=true;
#endif
            board.Present(PracticeFrames.Idle("同步中","更新牌面",""));
        };
        owner.PreviewKeyDown += (sender,e)=> { if(IsVisible) OnKey(sender,e); };
        Reset("四人 AI 练习", "选择练习或复盘", "仅限 Akagi 四人 AI 练习桌");
    }

    void Reset(string title, string action, string detail)
    {
        caption.Text = $"MahjongCodex     /     {title}";
        controls.Children.Clear();
        game = null;
        progress.Value = 0;
#if UNIFIED
        if(desk!=null) ResetDesk(title,action,detail);
        else
#endif
        board.Present(PracticeFrames.Idle("练习工具",action,detail));
        info.Text = "";
    }

    static string LogConsent(string mode,string path,string? analysis,bool cloud)
    {
        string consent=cloud ?
            "联合分析会将你的手牌、公开局面、合法动作、本地计算结果和 Akagi 的建议发送给 Codex。每次有效决策最多请求一次，会消耗当前订阅额度。" :
            "本场只显示原版 Akagi 的建议，不调用 Codex，也不消耗 Codex 订阅额度。";
        return $"{Mode(mode)} AI 练习桌 · {analysis}\n{path}\n\n助手只读取所选文件中新追加的一场练习，在本机记录手牌、参考、时延与点数。助手不会代替你操作网页。\n{consent}";
    }

    public void Lobby()
    {
        if (stop != null) return;
        Reset("四人 AI 练习", "准备练习", "确认练习桌与文件后连接    ·    开局前请等待提示");
#if UNIFIED
        if(desk==null)
#endif
        board.Present(new(false, "牌面示例", "未连接", "只读模式",
            ["2m","3m","4m","5p","6p","7p","2s","3s","4s","5s","6s","7s","1z","3z"],
            13,-1,-1,"准备练习",PracticeBrowser.Enabled ? "独立引擎无需选择日志，等待连接后再发牌" : "选择本次会话并确认连接，看到等待开局后再发牌",["4p"]));
        var format = Choice(108);
        format.Items.Add("四人东风"); format.Items.Add("四人半庄"); format.SelectedIndex = 0;
#if UNIFIED
        if(desk!=null) format.SelectedIndex=defaultFormat;
#endif
        var source = Choice(236);
        var candidates = new List<PracticeSource>();
        void Refresh()
        {
            candidates.Clear(); source.Items.Clear();
            try
            {
                var setup = AkagiSetup.Load(home);
                if (!setup.Discover) { info.Text = "已关闭会话查找。请手动选择本次练习的日志文件。"; return; }
                candidates.AddRange(setup.Sessions(home).Take(10));
                foreach (var c in candidates)
                    source.Items.Add(new ComboBoxItem { Content =
                        $"{Path.GetFileName(Path.GetDirectoryName(c.Path))}   {c.LastWriteUtc.ToLocalTime():HH:mm:ss}", ToolTip = c.Path });
                if (candidates.Count > 0 && (candidates.Count == 1 || candidates[0].LastWriteUtc > candidates[1].LastWriteUtc))
                    source.SelectedIndex = 0;
                info.Text = candidates.Count == 0 ? "未发现会话。请确认 Akagi 正在记录本次练习，再刷新会话。也可以手动选择日志文件。" :
                    "最近写入的会话排在最前面。请核对目录和时间，确认是本次练习后再开始分析。";
            }
            catch (Exception ex) when (Expected(ex)) { info.Text = "未能查找练习会话。请手动选择 inspector.jsonl，或到“偏好设置”检查日志目录。"; }
        }
        void Confirm(PracticeSource? selected, string path)
        {
            var mode = format.SelectedIndex == 0 ? "east_only" : "hanchan";
            var choice = MessageBox.Show(owner, $"{Mode(mode)} AI 练习桌\n{path}\n\n助手只读取所选文件中新追加的一场练习，在本机记录手牌、参考、时延与点数。助手不会代替你操作网页。\n\n是：启用 Codex。将本人手牌、公开牌局、合法动作、计算事实和 Akagi 参考发给 Codex，消耗当前订阅额度。每个有效决策最多一次。\n否：仅连接 Akagi。\n取消：不连接。",
                "本场是否使用 Codex 联合分析？", MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
            if (choice is MessageBoxResult.Yes or MessageBoxResult.No)
                _ = RunAsync(selected,path,mode,choice == MessageBoxResult.Yes ? JointAnalysis.Connect : null);
        }
#if UNIFIED
        if(desk!=null)
        {
            var analysis=Picker(defaultAnalysis,"Codex + Akagi","仅本地 Akagi");
            void ConfirmLog(PracticeSource? selected,string path)
            {
                var mode=format.SelectedIndex==0?"east_only":"hanchan";
                bool cloud=analysis.SelectedIndex==0;
                if(MessageBox.Show(owner,LogConsent(mode,path,analysis.SelectedItem?.ToString(),cloud),
                    "确认开始分析",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK)
                    _=RunAsync(selected,path,mode,cloud ? JointAnalysis.Connect : null);
            }
            LobbyDesk(format,analysis,source,Refresh,()=> {
                if(source.SelectedIndex<0) { info.Text="请先刷新并选择本次练习会话，或手动选择日志文件。"; return; }
                var c=candidates[source.SelectedIndex]; ConfirmLog(c,c.Path);
            },()=> {
                var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Akagi|inspector.jsonl",CheckFileExists=true};
                if(dialog.ShowDialog(owner)==true) ConfirmLog(null,dialog.FileName);
            });
            return;
        }
#endif
        controls.Children.Add(format);
        if (PracticeBrowser.Enabled) controls.Children.Add(Button("独立引擎开桌",() => {
            var mode=format.SelectedIndex==0?"east_only":"hanchan";
            var choice=MessageBox.Show(owner,$"{Mode(mode)} · 仅限本人四人 AI 练习桌。请在已打开的雀魂网页点击只读扩展。停止仅断开分析。\n\n是：本场启用 Codex，发送本人手牌、公开局面、合法动作、计算事实与模型参考，消耗订阅额度。\n否：仅使用本地模型。取消：不开桌。",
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
            if (dialog.ShowDialog(owner) == true) Confirm(null,dialog.FileName);
        }));
        controls.Children.Add(Button("我的复盘",() => { if(ReviewRequested==null) History(); else ReviewRequested(null); }));
        if(ReviewRequested==null) controls.Children.Add(Button("文字菜单",() => { ConsoleRequested = true; owner.Close(); }));
        if (ReviewRequested!=null)
            info.Text="独立引擎无需选择日志。备用模式请刷新会话，或从偏好设置配置完整 Akagi。";
        else if (PracticeBrowser.Enabled)
            info.Text="选赛制后点独立引擎开桌。使用完整 Akagi 备用时再点刷新。";
        else Refresh();
    }

    static bool Expected(Exception e) => e is IOException or UnauthorizedAccessException or ArgumentException
        or InvalidDataException or InvalidOperationException or FormatException or OverflowException
        or System.Text.Json.JsonException or System.ComponentModel.Win32Exception or OperationCanceledException;

    public Task MonitorAsync(PracticeSource source, string format) => RunAsync(source,source.Path,format);

    async Task RunAsync(PracticeSource? source, string path, string format, Func<IClock,JointAnalysis>? analyze = null)
    {
        Dispatcher.VerifyAccess();
        if (stop != null || closed || !IsVisible || format is not ("east_only" or "hanchan")) return;
        using var cancel = new CancellationTokenSource(TimeSpan.FromHours(2));
        stop = cancel;
        BusyChanged?.Invoke();
        SavedSlot = null;
        Rows = Responses = 0;
        Reset(Mode(format), "正在连接", "仅读取新开的一场");
        controls.Children.Add(Button("停止本场",()=>
        {
#if UNIFIED
            if(desk!=null) { unmarked=null; ClearExpired(); caption.Text="正在停止"; info.Text=""; }
#endif
            cancel.Cancel();
        }));
        long? saved = null;
        string outcome = "本场练习已结束，记录中没有你的舍牌。";
        bool closing = false;
        void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            closing = true;
            e.Cancel = true;
            cancel.Cancel();
        }
        owner.Closing += OnClosing;
        var clock = new MonotonicClock(TimeProvider.System);
        try
        {
            bool core=path.Length==0;
#if UNIFIED
            if(desk!=null && core) throw new InvalidDataException("missing_log");
#endif
            string? executable=core ? PracticeBrowser.Worker(home) : null;
            using var joint = analyze?.Invoke(clock);
            if (joint != null)
            {
                info.Text = "正在检查 Codex 订阅和隔离环境。请等到助手显示“已连接”和“等待开局”后再发牌。";
                await joint.WarmAsync(cancel.Token);
                caption.Text = $"MahjongCodex     /     {Mode(format)} · Codex 联合分析";
            }
            if(core)
            {
                info.Text="等待授权，请在雀魂标签页点击 MahjongCodex 只读扩展。";
                caption.Text=$"MahjongCodex     /     {Mode(format)} · 独立引擎"+(joint==null?"":" + Codex");
            }
#if UNIFIED
            if(core && desk!=null) caption.Text="等待 Chrome 扩展授权";
#endif
            var reader=core ? await PracticeBrowser.Open(cancel.Token) : null;
            await using var s=reader!=null ? new Session(reader,executable!,format,clock) :
                source==null ? new Session(path,format,home,clock) : new Session(source,format,home,clock);
            string? previousStatus = null;
            string? previousFailure=null;
            bool previousPending = false;
            Current = s;
            needsPaint = true;
#if UNIFIED
            using var live=Publish==null ? null : new LivePanel(value=>PublishTimed(value,clock),clock);
#endif
            while (!s.Finished)
            {
                var cycle = clock.Now;
                await s.Poll(cancel.Token);
                Rows = s.Rows;
                Responses = s.Responses;
                if (s.Finished) break;
                joint?.Tick(s);
                needsPaint |= s.RememberAnswers(joint?.CurrentAnswer, joint?.PreviousResult);
                needsPaint |= previousPending != (joint?.PreviousThinking == true);
                previousPending = joint?.PreviousThinking == true;
                needsPaint |= previousFailure != joint?.PreviousFailure;
                previousFailure = joint?.PreviousFailure;
                string? status=s.ModelStatus.Length>0 ? s.ModelStatus : joint?.Status;
                if(reader?.Waiting==true) status="正在等待页面提供可读动作记录。若进入练习桌后仍在等待，请停止分析。";
                if (previousStatus != status) needsPaint = true;
                previousStatus = status;
#if UNIFIED
                if(live!=null && owner.WindowState!=WindowState.Minimized)
                {
                    needsPaint |= live.Update(s,joint,restored);
                    restored=false;
                }
#endif
                if (owner.WindowState == WindowState.Minimized) needsPaint = true;
                else if (s.TakeUpdate() || needsPaint)
                {
                    needsPaint = false;
                    long start = Stopwatch.GetTimestamp();
                    var frame = reader?.Waiting==true ? PracticeFrames.Idle("已授权","等待数据源","尚未读取牌局") : PracticeFrames.Live(s,joint);
#if UNIFIED
                    if(desk!=null) LiveDesk(frame);
                    else
#endif
                    board.Present(frame);
                    double prepare = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
#if UNIFIED
                    if(desk==null)
#endif
                    {
                    info.Text = (s.CheckpointFailed ? "检查点写入失败 · " : "") + $"已读 {s.Rows} 条   ·   响应 {s.Responses} 条   ·   本批读取 {s.ReadMs:F1} ms   ·   处理 {s.ProcessMs:F1} ms   ·   准备牌面 {prepare:F1} ms";
                    if (status != null) info.Text = (s.CheckpointFailed ? "检查点写入失败 · " : "") + status;
                    else if (core) info.Text="独立引擎 · 本地 Akagi · 不调用 Codex";
                    }
#if UNIFIED
                    if(desk!=null)
                    {
                        ShowAnalysis(s,status,joint!=null,core,previousPending,previousFailure);
                    }
#endif
                    if (s.Flow.Suggestion != null)
                    {
                        await Dispatcher.Yield(DispatcherPriority.Loaded);
                        if (!needsPaint && !cancel.IsCancellationRequested && IsVisible && owner.WindowState != WindowState.Minimized &&
                            IsVisible && ActualWidth > 0 && ActualHeight > 0)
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
        catch (System.Net.HttpListenerException)
        {
            outcome="本机接收端口不可用。请检查是否已有另一场分析正在运行。";
        }
        catch (IOException e) when (e.Message=="read_unavailable")
        {
            outcome="记录不连续，助手已停止分析。请检查所选会话和日志文件，游戏不受影响。";
        }
        catch (IOException e) when (e.Message=="core_missing")
        {
            outcome="本地引擎缺失或校验失败";
        }
        catch (Exception e) when (path.Length==0 && e.Message!="codex_missing" && (Expected(e) || e is System.Net.WebSockets.WebSocketException or System.Net.ProtocolViolationException or IndexOutOfRangeException
            or System.Net.Http.HttpRequestException or KeyNotFoundException or System.Security.Cryptography.CryptographicException))
        {
            outcome=cancel.IsCancellationRequested ? "独立引擎已停止" : "只读连接中断或动作失同步，已停止分析";
        }
        catch (IOException e) when (e.Message=="codex_missing")
        {
            outcome = "未找到本机 Codex 桌面客户端。请检查安装位置，或改用仅本地 Akagi。";
        }
        catch (MahjongCodex.Codex.CodexFailure e)
        {
            outcome = $"联合分析未能启动。请检查 Codex 客户端后重试，或选择“仅本地 Akagi”。（预检错误码：{e.Code}）";
        }
        catch (Exception e) when (Expected(e))
        {
            outcome = e is OperationCanceledException ? "本场分析已停止。如需查找临时记录，请打开“逐巡复盘”中的“记录恢复与明细”。" :
                "连接已停止。请核对所选日志，并到“逐巡复盘”的“记录恢复与明细”查找临时记录。";
        }
        finally
        {
            owner.Closing -= OnClosing;
            stop = null;
            BusyChanged?.Invoke();
            Current = null;
#if UNIFIED
            expiry.Stop();
            unmarked=null;
            Publish?.Invoke(new());
#endif
            board.Present(PracticeFrames.Idle("已停止",outcome,""));
        }
        if (closing) { owner.Close(); return; }
        if (saved != null) { if(ReviewRequested==null) History(saved); else ReviewRequested(saved); }
        else
        {
            Reset(Mode(format),outcome,"请在下一场开始前重新连接。");
            controls.Children.Add(Button("返回首页",Lobby,true));
        }
    }
}
