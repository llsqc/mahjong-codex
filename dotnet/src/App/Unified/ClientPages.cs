using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Practice;

namespace MahjongCodex.App.Unified;

// One window and one session owner across the three original tabs.
public sealed partial class ClientPages
{
    sealed class Strip(string caption, FrameworkElement? body) : WrapPanel
    {
        public FrameworkElement? Body { get; }=body;
        public bool Active => Body!=null;
        public string Caption { get; }=caption;
    }

    readonly MainPanelWindow window;
    readonly string home;
    readonly TabControl tabs;
    readonly PracticePane practice;
    public MainPanelWindow Window => window;
    readonly Desktop.Comparison.ComparisonView comparison;
    bool locked;
    DisplaySnapshot displayed=new();

    sealed class TrialCommand(Action<object?> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add {} remove {} }
        public bool CanExecute(object? parameter)=>true;
        public void Execute(object? parameter)=>execute(parameter);
    }

    void Present(DisplaySnapshot snapshot,TrialSelection? selection)
    {
        // A refresh may add facts or a new primary to the same decision.
        // Only the selection can survive it, never the old advice or evidence.
        var turn=snapshot.Turn;
        if(selection!=null && (turn==null || selection.Key!=turn.Key ||
            !turn.Allows(selection.Action) || selection.Action.Id==turn.Primary?.Action.Id))
            selection=null;
        displayed=snapshot with {Trial=selection};
        window.Present(displayed);
        comparison.Present(displayed);
    }

    void Trial(object? parameter,bool reset)
    {
        if(displayed.Turn==null || practice.DisplayClock is not {} clock) return;
        var current=displayed.At(clock.Now);
        if(current.Turn is not {} turn)
        {
            Present(current,null);
            return;
        }
        if(parameter is TrialSelection selection)
        {
            if(selection.Key!=turn.Key || !turn.Allows(selection.Action)) return;
            Present(current,reset ? null : selection);
        }
        else if(reset && parameter==null) Present(current,null);
    }

    public ClientPages(string home)
    {
        this.home=home;
        var commands=new DisplayCommands(
            SelectTrial:new TrialCommand(p=>Trial(p,false)),
            ResetTrial:new TrialCommand(p=>Trial(p,true)));
        comparison=new(commands);
        window=new(new(comparison),commands,true) { WindowStartupLocation=WindowStartupLocation.CenterScreen };
        tabs=(TabControl)window.FindName("Surface");
        practice=new(home,window)
        {
            ReviewRequested=slot=>Navigate(1,slot),
            HomeRequested=()=>Navigate(0),
            RecoveryTools=RecoverTools,
            Publish=snapshot=>Present(snapshot,displayed.Trial)
        };
        window.Resources["MahjongCodex.TermText"]=(Func<string,FrameworkElement>)practice.TermText;
        practice.BusyChanged+=()=>Lock(practice.Busy);
        tabs.SelectionChanged+=(_,e)=> { if(e.OriginalSource==tabs && tabs.SelectedIndex>=0 && !locked) Select(); };
        Select();
    }

    void Lock(bool value)
    {
        locked=value;
        foreach(TabItem item in tabs.Items) item.IsEnabled=!value || item.IsSelected;
        if(tabs.Tag is Strip { Body: {} body }) body.IsEnabled=!value || practice.Busy;
    }

    void Navigate(int page,long? slot=null)
    {
        if(locked)return;
        if(tabs.SelectedIndex!=page) tabs.SelectedIndex=page;
        if(slot!=null) practice.History(slot);
    }

    Button Button(string text,System.Action click,bool primary=false)
    {
        var b=new Button{Content=text,Style=(Style)window.FindResource("V31.Button"),
            Padding=new Thickness(15,6,15,6),MinHeight=35,Margin=new Thickness(0,0,8,6)};
        if(!primary)
        {
            b.Background=Brushes.White;
            b.Foreground=(Brush)window.FindResource("V31.Felt");
            b.BorderBrush=(Brush)window.FindResource("V31.Line");
        }
        b.Click+=(_,_)=>click();
        return b;
    }

    static Expander More(string title,Func<FrameworkElement> create)
    {
        var more=new Expander {Header=title,Margin=new Thickness(0,15,0,22),Foreground=System.Windows.Media.Brushes.DarkSlateGray};
        more.Expanded+=(_,_)=>more.Content??=create();
        return more;
    }

    void Select()
    {
        // Detach the shared pane before reparenting between assistant and history.
        tabs.Tag=null;
        int page=tabs.SelectedIndex;
        FrameworkElement body;
        if(page==0) { practice.Lobby(); body=practice; }
        else if(page==1)
        {
            practice.History();
            body=practice;
        }
        else
        {
            var settings=new StackPanel {Margin=new Thickness(0,24,0,0)};
            settings.Children.Add(Label("偏好设置","Title"));
            settings.Children.Add(practice.Settings());
            settings.Children.Add(More("高级设置  ·  完整 Akagi 路径",Paths));
            body=settings;
        }
        tabs.Tag=new Strip(new[]{"四人练习","练习记录","本机设置"}[page],body);
        (tabs.Template?.FindName("Scroll",tabs) as ScrollViewer)?.ScrollToTop();
    }

    internal FrameworkElement RecoverTools()=>More("记录恢复与明细",Recovery);

    static TextBlock Label(string text,string style="Caption")
    {
        var block=new TextBlock {Text=text,Margin=new Thickness(0,0,8,10),TextWrapping=TextWrapping.Wrap};
        block.SetResourceReference(FrameworkElement.StyleProperty,"V31."+style);
        return block;
    }
    static TextBox Field(string value,int width=100)=>new(){Text=value,Width=width,Padding=new Thickness(7),
        VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,6),MinHeight=35};
    static ComboBox Choices(int width,params string[] values)
    {
        var combo=new ComboBox{Width=width,Margin=new Thickness(0,0,8,6),MinHeight=35,VerticalContentAlignment=VerticalAlignment.Center};
        foreach(var v in values)combo.Items.Add(v);
        if(values.Length>0)combo.SelectedIndex=0;
        return combo;
    }
    static WrapPanel Row(params UIElement[] children)
    {
        var r=new WrapPanel{Margin=new Thickness(0,3,0,4)};
        foreach(var c in children)r.Children.Add(c);
        return r;
    }
    static Border Card(string title,params UIElement[] children)
    {
        var p=new StackPanel();
        p.Children.Add(Label(title,"Heading"));
        foreach(var c in children)p.Children.Add(c);
        var b=new Border{Child=p};
        b.SetResourceReference(FrameworkElement.StyleProperty,"V31.Panel");
        return b;
    }
    static bool Expected(Exception e)=> e is IOException or InvalidDataException or ArgumentException or
        UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or
        System.ComponentModel.Win32Exception or FormatException or OverflowException or KeyNotFoundException;
    static void Try(TextBlock status,System.Action work,string? error=null)
    {
        try { status.Text=""; work(); }
        catch(Exception e) when(Expected(e))
        {
            status.Text=error??(e is IOException or UnauthorizedAccessException ?
                "无法读写本机文件。请检查文件位置和目录权限。" : "无法完成这项操作。请核对文件路径、练习记录和局巡范围后重试。");
        }
    }

    Border Paths()
    {
        var exe=Field("",455);
        var logs=Field("",455);
        var discover=new CheckBox{Content="自动发现最新会话",Margin=new Thickness(0,8,0,14)};
        var status=Label("");
        Try(status,()=>{
            var setup=AkagiSetup.Load(home);
            exe.Text=setup.Exe??"";
            logs.Text=setup.Logs??"";
            discover.IsChecked=setup.Discover;
        },"无法读取 Akagi 设置。请检查设置文件和目录权限。");
        string? Value(TextBox box)=>string.IsNullOrWhiteSpace(box.Text)?null:box.Text.Trim();
        AkagiSetup Read()=>new(Value(exe),Value(logs),discover.IsChecked==true);
        return Card("Akagi 路径",Label("程序位置用于启动原版 Akagi，logs 目录用于查找练习会话。留空的项目会使用默认位置。"),
            Label("程序位置"),Row(exe,Button("选择程序",()=>{
                var d=new Microsoft.Win32.OpenFileDialog{Filter="Akagi|akagi.exe"};
                if(d.ShowDialog(window)==true)exe.Text=d.FileName;
            })),Label("日志目录"),Row(logs,Button("选择目录",()=>{
                var d=new Microsoft.Win32.OpenFolderDialog{Title="选择 logs 目录"};
                if(d.ShowDialog(window)==true)logs.Text=d.FolderName;
            })),discover,
            Row(Button("保存设置",()=>Try(status,()=>{
                var setup=Read();
                setup.Save(home);
                status.Text=setup.Discover ? "设置已保存。请回到“对局助手”，刷新并选择本次练习。" :
                    "设置已保存。请回到“对局助手”，点击“选文件”手动选择本次练习的日志。";
            },"未能保存 Akagi 设置。请检查路径和设置目录的写入权限后重试。"),true),
                Button("启动完整 Akagi",()=>Try(status,()=>{
                    var setup=Read();
                    var path=setup.Resolve(home);
                    if(MessageBox.Show(window,path,"确认启动原版 Akagi",MessageBoxButton.OKCancel,MessageBoxImage.Question,
                        MessageBoxResult.Cancel)==MessageBoxResult.OK)
                        status.Text=setup.Launch(home)?"已启动原版 Akagi。":"原版 Akagi 已在运行。";
                },"未能启动 Akagi。请检查程序位置和访问权限。"))),status);
    }
}
