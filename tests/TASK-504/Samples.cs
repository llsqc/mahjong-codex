using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.Presentation;

static class Samples
{
    public static StackPanel Build()
    {
        var type=typeof(TileFace).Assembly.GetType("MahjongCodex.Desktop.Theme.KnowledgeView",true)!;
        var groups=type.GetMethod("Groups")!.CreateDelegate<Func<string[],string[][],int[][],FrameworkElement>>();
        var table=type.GetMethod("Table")!.CreateDelegate<Func<string[],string[][],FrameworkElement>>();
        var panel=new StackPanel {Background=Brushes.White};
        void Add(string title,FrameworkElement element)
        {
            panel.Children.Add(new TextBlock { Text=title, FontSize=19, FontWeight=FontWeights.SemiBold,
                Foreground=Brushes.DarkSlateGray, Margin=new Thickness(0,12,0,8) });
            panel.Children.Add(element);
        }
        Add("平和　四组顺子与雀头",groups(["顺子","顺子","顺子","顺子","雀头"],
            [["2m","3m","4m"],["3p","4p","0p"],["6s","7s","8s"],["4m","5m","6m"],["2s","2s"]],
            [[],[],[],[2],[]]));
        Add("现物",groups(["对家牌河","准备打出"],[["2p","4m","7s"],["4m"]],[[1],[0]]));
        Add("点差对照",table(["和牌对象","荣和点数","与东家的点差"],[["东家","2,000点","领先1,000点"],["另一家","2,000点","落后1,000点"]]));
        Add("支付表",table(["和牌者","和法","庄家支付","每位闲家支付"],[["闲家","自摸","4,000点","2,000点"],["庄家","自摸","—","4,000点"]]));
        Add("局部示例",groups(["原有搭子","摸入","组成顺子"],[["4p","6p"],["5p"],["4p","5p","6p"]],[[],[0],[1]]));
        Add("两种拆法",groups(["左侧顺子","剩余","或取右侧顺子","剩余"],
            [["2m","3m","4m"],["5m","6m"],["4m","5m","6m"],["2m","3m"]],[[],[],[],[]]));
        Add("文字说明",groups(["忽略本场与供托，只比较两家的点差。"],[[]],[[]]));
        return panel;
    }

    static IEnumerable<T> Walk<T>(DependencyObject node) where T:FrameworkElement
    {
        if (node is UIElement {Visibility:not Visibility.Visible}) yield break;
        if (node is T item) yield return item;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            foreach(var c in Walk<T>(VisualTreeHelper.GetChild(node,i))) yield return c;
    }

    public static void Validate(StackPanel sample,int width,Action<bool,string> check)
    {
        var hand=Walk<TileFace>(sample.Children[1]).ToArray();
        check(hand.Length==14 && hand.All(f=>!f.Focusable && !f.IsTabStop),"14 non-interactive faces");
        string Label(TileFace f)=>UIElementAutomationPeer.CreatePeerForElement(f)!.GetName();
        check(Label(hand[5]).Contains("顺子，赤五筒") && Label(hand[^1]).Contains("雀头，二索"),"reader names");
        var safe=Walk<TileFace>(sample.Children[3]).Select(Label).ToArray();
        check(safe.Contains("对家牌河，四万，关键牌") && safe.Contains("准备打出，四万，关键牌"),"highlight role");
        check(Walk<TileFace>(sample).All(tile=>{
            var rect=tile.TransformToAncestor(sample).TransformBounds(new Rect(tile.RenderSize));
            return rect.Left>=-1 && rect.Right<=width+1 && rect.Width>24;
        }),"tile bounds");
        var table=(Grid)sample.Children[7];
        check(table.ColumnDefinitions.Count==(width<568?1:4),"responsive table");
        var cells=Walk<TextBlock>(table).Where(cell=>AutomationProperties.GetName(cell).Length>0).ToArray();
        check(cells.Length==(width<568?8:12) &&
            cells.Any(cell=>AutomationProperties.GetName(cell)=="庄家支付，4,000点"),"payment reader");
        check(cells.All(c=>c.Text.StartsWith("和牌者") || !AutomationProperties.GetName(c).StartsWith("和牌者，") ||
            width>=568),"narrow labels");
        check(Walk<TextBlock>(sample).Any(b=>b.Text.StartsWith("忽略本场")),"text only");
    }

    public static void Show(StackPanel sample,ComparisonView ui,DisplaySnapshot split,DisplaySnapshot pressure,
        Action<bool,string> check)
    {
        var content=new StackPanel{Margin=new Thickness(18),MaxWidth=820};
        var before=new Button{Content="返回目录",HorizontalAlignment=HorizontalAlignment.Left};
        var after=new Button{Content="关联词",HorizontalAlignment=HorizontalAlignment.Left};
        content.Children.Add(before);
        content.Children.Add(sample);
        content.Children.Add(after);
        var scroll=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var win=new Window {Content=scroll,Title="TASK-504 合成控件检查",ShowActivated=false,Width=1440,Height=900};
        void Layout()
        {
            win.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
            win.UpdateLayout();
        }
        win.Show();
        Layout();
        System.Windows.Input.FocusManager.SetFocusedElement(win,before);
        void Save(string name,int width,int height,double scale=1)
        {
            win.Width=width;
            win.Height=height;
            content.LayoutTransform=new ScaleTransform(scale,scale);
            Layout();
            var dpi=VisualTreeHelper.GetDpi(scroll);
            var bitmap=new RenderTargetBitmap((int)Math.Ceiling(scroll.ActualWidth*dpi.DpiScaleX),
                (int)Math.Ceiling(scroll.ActualHeight*dpi.DpiScaleY),dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);
            bitmap.Render(scroll);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file=File.Create("scratch/m1/"+name+".png");
            encoder.Save(file);
            check(scroll.ScrollableWidth==0 && scroll.HorizontalOffset==0,"no horizontal scroll");
            Console.WriteLine($"{name} {width}x{height} DPI scale {dpi.DpiScaleX:P0} layout {scale:P0} client {bitmap.PixelWidth}x{bitmap.PixelHeight}");
        }
        try
        {
            scroll.Background=Brushes.White;
            Save("wide",1440,900);
            Save("compact",1120,760);
            Save("medium",760,720);
            Save("narrow",580,740);
            Save("narrow125",580,740,1.25);
            check(System.Windows.Input.FocusManager.GetFocusedElement(win)==before,"logical focus retained");
            scroll.ScrollToBottom();
            Save("bottom",580,740,1.25);
            content.Children.Clear();
            content.MaxWidth=1140;
            content.Children.Add(ui);
            ui.Present(split);
            ((ToggleButton)ui.FindName("Versus")).IsChecked=true;
            scroll.ScrollToTop();
            Save("compare",1120,760);
            ui.Present(pressure);
            var evidence=(ToggleButton)ui.FindName("Evidence");
            evidence.IsChecked=true;
            evidence.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Save("risk",1120,760);
            scroll.ScrollToBottom();
            Save("risk125",580,740,1.25);
            foreach(var token in new[]{"24种","86张","21种","75张"})
            {
                var block=Walk<TextBlock>(ui).Single(b=>b.Text==token);
                check(block.ActualWidth+block.Margin.Right>=block.DesiredSize.Width-0.5 && block.ActualHeight>0,"units "+token);
            }
        }
        finally { win.Close(); }
    }
}
