using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using IClock = MahjongCodex.Domain.IClock;
using MahjongCodex.Desktop.Practice;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;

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
        area.Children.Clear();
        foreach(var child in new FrameworkElement[]{caption,controls})
            if(child.Parent is System.Windows.Controls.Panel parent) parent.Children.Remove(child);
        desk!.Children.Clear();
        var review=title=="练习复盘";
        caption.Text=review ? "逐巡复盘" : "对局助手";
        caption.FontSize=29;
        caption.FontWeight=FontWeights.Bold;
        caption.Margin=new(0,0,0,15);
        desk.Children.Add(caption);
        progress.Visibility=Visibility.Collapsed;
        if(review)
        {
            desk.Children.Add(controls);
            progress.Margin=new(0,12,0,16);
            desk.Children.Add(progress);
            desk.Children.Add(area);
            area.Children.Add(Panel(Text("暂无完整练习记录","Heading"),
                Text("这里显示本目录内已保存的练习。独立引擎只做实时分析，不写入复盘。","Caption")));
            desk.Children.Add(info);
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
            desk.Children.Add(info);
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
            Text("本次运行有效。开始分析前仍需确认，选择本地模式不会调用 Codex。","Caption"));
    }

    void LobbyDesk(ComboBox format,ComboBox source,System.Action refresh,System.Action connect,System.Action file)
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
        var copy=Column(Light("雀魂  ·  四人 AI 练习","Caption"),Light("准备开始对局","Title"),
            Light("连接后在这里查看手牌、推荐操作和判断依据。"));
        copy.VerticalAlignment=VerticalAlignment.Center;
        hero.Children.Add(copy);
        area.Children.Add(Felt(hero));
        var analysis=Picker(defaultAnalysis,"Codex + Akagi","仅本地 Akagi");
        var start=Button("开始分析   →",()=>{
            string mode=format.SelectedIndex==0?"east_only":"hanchan";
            bool cloud=analysis.SelectedIndex==0;
            string consent=cloud ?
                "本场将通过现有订阅向 Codex 发送本人手牌、公开局面、合法动作、计算事实和 Akagi 参考，消耗订阅额度。" :
                "本场只使用本地 Akagi，不调用 Codex。";
            if(MessageBox.Show(owner,$"{PracticeText.Mode(mode)} · 仅限本人 AI 练习桌。\n请在目标雀魂页点击只读扩展。助手只接收当前牌局数据，停止不会关闭网页。\n\n{consent}",
                "确认开始分析",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK)
                _=RunAsync(null,"",mode,cloud ? JointAnalysis.Connect : null);
        },true);
        start.MinWidth=145;
        start.MinHeight=42;
        var launch=Button("打开雀魂",()=>{
            try { PracticeBrowser.Launch(); }
            catch(Exception e) when(Expected(e)) { info.Text="请自行用 Chrome 打开雀魂网页版。"; }
        });
        var actions=new WrapPanel();
        actions.Children.Add(start);
        actions.Children.Add(launch);
        area.Children.Add(Panel(Text("网页练习","Heading"),Inputs(format,analysis,actions),
            Text("在普通 Chrome 中打开雀魂，开始分析后点击该标签页的 MahjongCodex 只读扩展。"),
            Text("首次请从程序目录加载 ChromeReader 扩展。停止分析不会关闭网页。本模式不保存复盘。","Caption")));
        var row=new WrapPanel();
        row.Children.Add(source);
        row.Children.Add(Button("刷新",refresh));
        row.Children.Add(Button("连接练习桌",connect));
        row.Children.Add(Button("选文件",file));
        area.Children.Add(new Expander{Header="备用连接  ·  完整 Akagi 日志",Margin=new(0,6,0,0),
            Content=Panel(Text("使用上方赛制，连接时单独确认是否启用 Codex。","Caption"),row)});
        info.Text="";
    }

    // Expire even while a browser read is pending. Stop and minimize disarm the timer.
    readonly DispatcherTimer expiry=new(DispatcherPriority.Normal);
    void PublishTimed(DisplaySnapshot value,IClock clock)
    {
        expiry.Stop();
        Publish?.Invoke(value);
        if(value.Turn is not {} turn) return;
        var remaining=turn.Deadline-clock.Now;
        if(remaining<=TimeSpan.Zero) ClearExpired();
        else { expiry.Interval=remaining; expiry.Start(); }
    }

    void ClearExpired()
    {
        expiry.Stop();
        Publish?.Invoke(new());
        caption.Text="等待下一次决策";
        info.Text="";
    }

    void LiveDesk(BoardFrame frame)
    {
        caption.Text=frame.Action.Contains("已过期") ? "等待下一次决策" : frame.Status+"   ·   "+frame.Action;
        if(frame.Dora.Length>0) caption.Text+="      宝牌指示  "+string.Join("  ",frame.Dora.Select(PracticeText.TileName));
    }

    void ReviewDesk(BoardFrame frame)
    {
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
                Light("宝牌指示   "+string.Join("  ",frame.Dora.Select(PracticeText.TileName)),"Caption"))));
        }
        area.Children.Add(Panel(Text(frame.Status,"Caption"),Text(frame.Review ? "建议  "+frame.Action : frame.Action,"Heading"),Text(frame.Detail)));
    }
}
