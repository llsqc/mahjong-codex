using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using IClock = MahjongCodex.Domain.IClock;
using MahjongCodex.Desktop.Practice;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Replay;

namespace MahjongCodex.Practice;

public sealed partial class PracticePane
{
    StackPanel? desk;
    readonly StackPanel area=new();
    bool restored;
    int defaultFormat;
    int defaultAnalysis;
    public System.Action<DisplaySnapshot>? Publish { get; init; }
    public Func<FrameworkElement>? RecoveryTools { get; init; }

    TextBlock Text(string value,string style="Body")=>new(){
        Text=value,Style=(Style)owner.FindResource("V31."+style),TextWrapping=TextWrapping.Wrap,
        VerticalAlignment=VerticalAlignment.Center,Margin=new(0,4,14,5)
    };
    static StackPanel Column(params UIElement[] children)
    {
        var col=new StackPanel();
        foreach(var child in children) col.Children.Add(child);
        return col;
    }
    Border Panel(params UIElement[] children)=>new(){
        Child=Column(children),Style=(Style)owner.FindResource("V31.Panel"),Margin=new(0,0,0,14)
    };
    Grid Felt(FrameworkElement child)
    {
        var grid=new Grid{Margin=new(0,0,0,20)};
        grid.Children.Add(new ContentPresenter {Content="felt",ContentTemplate=(DataTemplate)owner.FindResource("V31.Table")});
        child.Margin=new(32,26,30,26);
        grid.Children.Add(child);
        return grid;
    }
    TextBlock Light(string value,string style="Body")
    {
        var t=Text(value,style);
        t.Foreground=style=="Caption" ? Ink("#C7E8DA") : Brushes.White;
        return t;
    }

    void BuildDesk()
    {
        // Reuse the existing session controls, including their cancellation and keyboard handling.
        foreach(var c in new FrameworkElement[]{pin,caption,controls,info,progress})
            ((System.Windows.Controls.Panel)c.Parent).Children.Remove(c);
        expiry.Tick+=(_,_)=>ClearExpired();
        Background=Brushes.Transparent;
        Foreground=Ink("#20372F");
        FontFamily=(FontFamily)owner.FindResource("V31.Font");
        desk=new StackPanel{Margin=new(0,20,0,0)};
        Content=desk;
        pin.Foreground=Ink("#116347");
        caption.Foreground=Ink("#20372F");
        caption.TextWrapping=TextWrapping.Wrap;
        info.Foreground=Ink("#526E60");
        progress.Foreground=Ink("#116347");
        progress.Background=Ink("#DFE4DC");
    }

    void ResetDesk(string title,string action,string detail)
    {
        ResetReading();
        analysisStatus=null;
        area.Children.Clear();
        foreach(var child in new FrameworkElement[]{caption,controls,info})
            if(child.Parent is System.Windows.Controls.Panel parent) parent.Children.Remove(child);
        desk!.Children.Clear();
        var review=title=="练习复盘";
        caption.Text=review ? "逐巡复盘" : "对局助手";
        caption.FontSize=29;
        caption.FontWeight=FontWeights.Bold;
        caption.Margin=new(0,0,0,15);
        if(!Busy)
        {
            var heading=new DockPanel();
            var library=LibraryButton(review);
            DockPanel.SetDock(library,Dock.Right);
            heading.Children.Add(library);
            heading.Children.Add(review ? new QuantityPanel { Children={caption} } : caption);
            desk.Children.Add(heading);
        }
        progress.Visibility=Visibility.Collapsed;
        if(review)
        {
            desk.Children.Add(controls);
            progress.Margin=new(0,12,0,16);
            desk.Children.Add(progress);
            desk.Children.Add(area);
            area.Children.Add(Panel(Text("还没有完整的练习记录","Heading"),
                Text("完成练习后，可以在这里逐巡查看自己的舍牌和 Akagi 的建议。中途退出的对局可在下方查找临时记录。","Caption")));
            desk.Children.Add(new QuantityPanel { Children={info} });
            if(RecoveryTools!=null) desk.Children.Add(RecoveryTools());
            return;
        }
        if(Busy)
        {
            caption.Text="正在连接";
            caption.FontSize=20;
            caption.Margin=new(0,4,0,0);
            desk.Children.Clear();
            var bar=new DockPanel();
            DockPanel.SetDock(controls,Dock.Right);
            bar.Children.Add(controls);
            bar.Children.Add(caption);
            desk.Children.Add(bar);
            desk.Children.Add(new QuantityPanel { Children={info} });
            return;
        }
        desk.Children.Add(area);
        area.Children.Add(Panel(Text(action,"Heading"),Text(detail,"Caption")));
        desk.Children.Add(controls);
        desk.Children.Add(info);
    }

    static ComboBox Picker(int index,params string[] items)
    {
        var c=Choice(164);
        c.Height=42;
        foreach(var item in items)c.Items.Add(item);
        c.SelectedIndex=index;
        return c;
    }

    FrameworkElement Inputs(ComboBox format,ComboBox analysis,FrameworkElement extra)
    {
        var row=new WrapPanel{Margin=new(0,10,0,12)};
        format.Height=42;
        format.MinWidth=156;
        row.Children.Add(Column(Text("赛制","Caption"),format));
        row.Children.Add(Column(Text("分析方式","Caption"),analysis));
        extra.VerticalAlignment=VerticalAlignment.Bottom;
        row.Children.Add(extra);
        return row;
    }

    public FrameworkElement Settings()
    {
        var f=Picker(defaultFormat,"四人东风","四人半庄");
        var a=Picker(defaultAnalysis,"Codex + Akagi","仅本地 Akagi");
        f.SelectionChanged+=(_,_)=>defaultFormat=f.SelectedIndex;
        a.SelectionChanged+=(_,_)=>defaultAnalysis=a.SelectedIndex;
        pin.Margin=new(20,0,0,16);
        if(pin.Parent is System.Windows.Controls.Panel parent) parent.Children.Remove(pin);
        return Panel(Text("练习偏好","Heading"),Inputs(f,a,pin),
            Text("赛制、分析方式和窗口置顶仅在本次运行期间有效。每场开始前仍需确认。选择“仅本地 Akagi”时不会调用 Codex。","Caption"));
    }

    void LobbyDesk(ComboBox format,ComboBox analysis,ComboBox source,System.Action refresh,System.Action connect,System.Action file)
    {
        area.Children.Clear();
        var hero=new DockPanel{MinHeight=132};
        var faces=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var code in new[]{"1z","2z","3z","4z"})
            faces.Children.Add(new TileFace{Tile=new(code),Margin=new(3,7,3,5)});
        var art=new Viewbox {Child=faces,Width=252,StretchDirection=StretchDirection.DownOnly};
        DockPanel.SetDock(art,Dock.Right);
        hero.Children.Add(art);
        hero.SizeChanged+=(_,_)=>art.Visibility=hero.ActualWidth<650?Visibility.Collapsed:Visibility.Visible;
        var copy=Column(Light("雀魂  ·  四人 AI 练习","Caption"),Light("准备连接练习桌","Title"),
            Light("连接后，你可以在这里查看手牌、建议和判断依据。"));
        copy.VerticalAlignment=VerticalAlignment.Center;
        hero.Children.Add(copy);
        area.Children.Add(Felt(hero));
        var row=new WrapPanel{Margin=new(0,6,0,6)};
        source.Height=42;
        source.VerticalAlignment=VerticalAlignment.Center;
        row.Children.Add(source);
        row.Children.Add(Button("刷新会话",refresh));
        row.Children.Add(Button("选择日志文件",file));
        var start=Button("开始分析   →",connect,true);
        start.MinHeight=42;
        area.Children.Add(Panel(Text("原版 Akagi 会话","Heading"),
            Text("请确认 Akagi 正在记录本次练习，再刷新并选择会话。也可手动选择 inspector.jsonl，核对路径后确认开始分析。"),
            row,Inputs(format,analysis,start),
            Text("请等到助手显示“已连接”和“等待开局”后再发牌。助手只读取所选日志中新追加的一场练习，不会操作网页。","Caption")));
        info.Text="";
    }

    // Expire even while a browser read is pending. Stop and minimize disarm the timer.
    readonly DispatcherTimer expiry=new(DispatcherPriority.Normal);
    DisplaySnapshot? unmarked;
    internal IClock? DisplayClock { get; private set; }
    void PublishTimed(DisplaySnapshot value,IClock clock)
    {
        DisplayClock=clock;
        expiry.Stop();
        unmarked=value.Turn==null ? null : value with { Turn=null, Trial=null };
        Publish?.Invoke(value);
        if(value.Turn is not {} turn || turn.Deadline==TimeSpan.MaxValue) return;
        var remaining=turn.Deadline-clock.Now;
        if(remaining<=TimeSpan.Zero) ClearExpired();
        else { expiry.Interval=remaining; expiry.Start(); }
    }

    void ClearExpired()
    {
        CloseBrief();
        expiry.Stop();
        Publish?.Invoke(unmarked ?? new());
        unmarked=null;
        if(Current is {} session) ShowAnalysis(session,null,false,false,expired:true);
        else { caption.Text="等待下一次决策"; info.Text=""; }
    }

    void ShowAnalysis(Session session,string? status,bool joint,bool core,bool previousPending=false,string? previousFailure=null,bool expired=false)
    {
        var key=expired ? null : session.Flow.Snapshot?.Key;
        if(expired || !Equals(termTurn,key)) CloseBrief();
        termTurn=key;
        // Preserve the status contract independently of visible copy.
        if(session.Note is {} note)
        {
            bool review=expired || session.Flow.Suggestion==null;
            if(review) caption.Text="本巡分析 · 仅供回看";
            analysisStatus=note.Text + (note.Codex==null && joint && !review ? "    " + status : "");
        }
        else
        {
            if(expired) caption.Text="等待下一次决策";
            analysisStatus=status ?? (core ? "独立引擎 · 本地 Akagi" : "原版 Akagi · 只读日志");
        }
        if(session.PreviousNote is {} previous)
        {
            if(previousPending && session.Note==null && !expired) analysisStatus="等待本巡 Akagi 参考";
            analysisStatus+="\n上一巡 · 仅供回看    "+previous.Text +
                (previous.Codex!=null ? "" : previousPending ? "    Codex 分析中" :
                    previousFailure!=null ? $"    Codex 未返回（{previousFailure}）" : "");
        }
        string copy=AnalysisCopy(session,status,joint,core,previousPending,previousFailure,expired);
        if(session.CheckpointFailed)
        {
            const string warning="检查点写入失败 · ";
            analysisStatus=warning+analysisStatus;
            copy="当前对局的临时记录保存失败。若程序意外退出，部分进度可能无法恢复。\n"+copy;
        }
        if(info.Parent is StackPanel host) LinkWords(info,copy,host,false);
        else info.Text=copy;
    }

    void LiveDesk(BoardFrame frame)
    {
        caption.Text=frame.Action.Contains("已过期") ? "等待下一次决策" : frame.Status+"   ·   "+frame.Action;
        if(frame.SuggestedIndex>=0) caption.Text="本巡概览";
        if(frame.Dora.Length>0) caption.Text+="      宝牌指示  "+string.Join("  ",frame.Dora.Select(t=>MoveText(PracticeText.TileName(t))));
    }

    void ReviewDesk(BoardFrame frame,PracticeDiscard? play=null,PracticeDetail? detail=null,bool rebuilt=false)
    {
        CloseBrief();
        progress.Visibility=Visibility.Visible;
        area.Children.Clear();
        if(frame.Tiles.Length>0)
        {
            var faces=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,18,0,12)};
            for(int i=0;i<frame.Tiles.Length;i++)
                faces.Children.Add(new TileFace{Tile=new(frame.Tiles[i]),
                    Mark=i==frame.SuggestedIndex ? TileMark.Primary : i==frame.PlayedIndex ? TileMark.Candidate : TileMark.None,
                    Margin=new(i==frame.DrawIndex?16:2,9,2,5)});
            area.Children.Add(Felt(Column(Light(frame.Round+"     "+frame.Score,"Heading"),
                new Viewbox{Child=faces,StretchDirection=StretchDirection.DownOnly},
                Light(frame.Dora.Length==0 ? "未记录宝牌指示牌" : "宝牌指示   "+string.Join("  ",frame.Dora.Select(t=>MoveText(PracticeText.TileName(t)))),"Caption"))));
        }
        if(play==null) area.Children.Add(Panel(Text(frame.Action,"Heading"),Text(frame.Detail)));
        else
        {
            var summary=Text("");
            var host=new QuantityPanel { Children={summary} };
            LinkWords(summary,ReviewCopy(play,detail,rebuilt),host,true);
            area.Children.Add(Panel(Text(ReviewTitle(play),"Heading"),host,
                Text("同巡参考是 Akagi 在这一巡给出的建议。舍牌不同，或同种牌的手切、摸切方式不同，都算分歧。分歧本身不能说明谁打错了。","Caption")));
        }
    }
}
