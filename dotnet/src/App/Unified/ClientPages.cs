using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MahjongCodex.App.Demo;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Practice;

namespace MahjongCodex.App.Unified;

// Keep the three original tabs and their view models alive. Only replace their content.
internal sealed partial class ClientPages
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
    readonly System.Action hideOverlay;
    readonly JournalCommands history;
    readonly string[][] labels=[
        ["离线演示","网页练习"],
        ["当前复盘","练习记录","对局存档","未完成与重建"],
        ["通用偏好","Akagi 路径"]
    ];
    public bool Embedded => tabs.Tag is Strip { Active:true };
    bool locked;

    public ClientPages(MainPanelWindow window,string home,IEnumerable<DemoMatch> matches,System.Action hideOverlay)
    {
        this.window=window;
        this.home=home;
        this.hideOverlay=hideOverlay;
        tabs=(TabControl)window.FindName("Surface");
        history=new(home,matches.ToDictionary(m=>m.Id));
        practice=new(home,window)
        {
            ReviewRequested=slot=>Navigate(1,1,slot),
            HomeRequested=()=>Navigate(0,1)
        };
        practice.BusyChanged+=()=>Lock(practice.Busy);
        tabs.SelectionChanged+=(_,e)=> { if(e.OriginalSource==tabs && tabs.SelectedIndex>=0) Select(0); };
        Select(0);
    }

    void Lock(bool value)
    {
        locked=value;
        foreach(TabItem item in tabs.Items) item.IsEnabled=!value || item.IsSelected;
        if(tabs.Tag is Strip strip)
        {
            strip.IsEnabled=!value;
            if(strip.Body!=null && strip.Body!=practice) strip.Body.IsEnabled=!value;
        }
    }

    public void ShowDemo()=>Navigate(0,0);
    void Navigate(int page,int section,long? slot=null)
    {
        if(locked)return;
        tabs.SelectedIndex=page;
        Select(section,slot);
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

    void Select(int section,long? slot=null)
    {
        if(locked)return;
        int page=tabs.SelectedIndex;
        FrameworkElement? body=null;
        if(section!=0)
        {
            hideOverlay();
            if(page==0 || page==1 && section==1)
            {
                practice.Height=Math.Clamp(window.ActualHeight-224,460,625);
                if(page==0) practice.Lobby();
                else practice.History(slot);
                body=practice;
            }
            else body=page==2 ? Paths() : section==2 ? Archives() : Recovery();
        }
        var bar=new Strip(labels[page][section],body){Margin=new Thickness(0,14,0,5)};
        for(int i=0;i<labels[page].Length;i++)
        {
            int option=i;
            bar.Children.Add(Button(labels[page][i],()=>Select(option),option==section));
        }
        tabs.Tag=bar;
        (tabs.Template?.FindName("Scroll",tabs) as ScrollViewer)?.ScrollToTop();
    }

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
    static void Try(TextBlock status,System.Action work)
    {
        try { work(); }
        catch(Exception e) when(Expected(e))
        {
            status.Text=e is IOException or UnauthorizedAccessException ?
                "读写失败。请检查文件、目录和权限，导出不会覆盖已有文件。" : "无法完成操作。请核对路径、记录和局巡范围。";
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
        });
        string? Value(TextBox box)=>string.IsNullOrWhiteSpace(box.Text)?null:box.Text.Trim();
        AkagiSetup Read()=>new(Value(exe),Value(logs),discover.IsChecked==true);
        return Card("Akagi 路径",Label("独立引擎由主程序自动管理。以下设置仅用于完整 Akagi 备用模式，留空时使用默认位置。"),
            Label("程序位置"),Row(exe,Button("选择程序",()=>{
                var d=new Microsoft.Win32.OpenFileDialog{Filter="Akagi|akagi.exe"};
                if(d.ShowDialog(window)==true)exe.Text=d.FileName;
            })),Label("日志目录"),Row(logs,Button("选择目录",()=>{
                var d=new Microsoft.Win32.OpenFolderDialog{Title="选择 logs 目录"};
                if(d.ShowDialog(window)==true)logs.Text=d.FolderName;
            })),discover,
            Row(Button("保存设置",()=>Try(status,()=>{Read().Save(home);status.Text="已保存，返回网页练习后刷新会话。";}),true),
                Button("启动完整 Akagi",()=>Try(status,()=>{
                    var setup=Read();
                    var path=setup.Resolve(home);
                    if(MessageBox.Show(window,path,"确认启动备用程序",MessageBoxButton.OKCancel,MessageBoxImage.Question,
                        MessageBoxResult.Cancel)==MessageBoxResult.OK)
                        status.Text=setup.Launch(home)?"已启动备用程序。":"备用程序已在运行。";
                }))),status);
    }
}
