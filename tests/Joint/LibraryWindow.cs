using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using MahjongCodex.App.Unified;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

static partial class WindowCheck
{
    static async Task ScrollChecks(string root,int width,int height)
    {
        string home=Directory.CreateDirectory(Path.Combine(root,"cold-"+width)).FullName;
        var app=new ClientPages(home);
        var window=app.Window;
        window.WindowStartupLocation=WindowStartupLocation.Manual;
        window.Left=SystemParameters.VirtualScreenLeft-4000;
        window.Top=SystemParameters.VirtualScreenTop-3000;
        window.ShowActivated=false;
        window.ShowInTaskbar=false;
        window.Show();
        try
        {
            await Task.Delay(120);
            var content=(FrameworkElement)window.Content;
            window.Width+=width-content.ActualWidth;
            window.Height+=height-content.ActualHeight;
            await Task.Delay(200);
            var tabs=(TabControl)window.FindName("Surface");
            var scroll=(ScrollViewer)tabs.Template.FindName("Scroll",tabs);
            var pane=Descendants(scroll).OfType<PracticePane>().Single();
            Button Find(string name)=>Descendants(pane).OfType<Button>().Single(b=>b.IsVisible && Equals(b.Content,name));
            void Press(string name)
            {
                var button=Find(name);
                if(!button.IsEnabled) throw new Exception(name);
                typeof(ButtonBase).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(button,null);
            }
            void CheckPosition(string what,double y,string? back=null)
            {
                double top=back==null ? 0 : Find(back).TranslatePoint(new Point(),scroll).Y;
                Console.WriteLine($"{width}x{height} DPI {VisualTreeHelper.GetDpi(content).PixelsPerInchX} {what} offset={scroll.VerticalOffset:F2} expected={y:F2} button={top:F2}");
                if(Math.Abs(scroll.VerticalOffset-y)>1 || top<0) throw new Exception("page moved "+what);
            }
            void CheckRow(string stage,string expected)
            {
                var list=Descendants(pane).OfType<ListBox>().Single(x=>x.IsVisible);
                var inner=Descendants(list).OfType<ScrollViewer>().First();
                if(list.SelectedItem is not ListBoxItem row || !row.IsVisible ||
                    System.Windows.Automation.AutomationProperties.GetName(row)!=expected) throw new Exception(stage+" selection");
                double top=row.TranslatePoint(new Point(),scroll).Y;
                double bottom=row.TranslatePoint(new Point(0,row.ActualHeight),scroll).Y;
                double start=inner.TranslatePoint(new Point(),scroll).Y;
                double end=inner.TranslatePoint(new Point(0,inner.ActualHeight),scroll).Y;
                Console.WriteLine($"{stage} {expected} index={list.SelectedIndex} y={top:F2}..{bottom:F2} list={start:F2}..{end:F2} page=0..{scroll.ViewportHeight:F2} offset={inner.VerticalOffset:F2}");
                if(top<Math.Max(0,start)-1 || bottom>Math.Min(scroll.ViewportHeight,end)+1)
                    throw new Exception("selected row clipped "+stage);
            }
            async Task<double> Move()
            {
                scroll.ScrollToVerticalOffset(95);
                await Task.Delay(300);
                if(scroll.VerticalOffset<10) throw new Exception("no scroll range");
                return scroll.VerticalOffset;
            }

            Press("麻将知识库");
            await Task.Delay(800);
            CheckPosition("cold",0,"返回对局助手");
            var search=Descendants(pane).OfType<TextBox>().Single();
            bool fixedView=typeof(PracticePane).GetMethod("RevealResult",BindingFlags.Instance|BindingFlags.NonPublic)!=null;
            if(fixedView) CheckRow("cold","现物");
            if(!search.IsKeyboardFocusWithin) throw new Exception("cold focus");
            search.Text="genbutsu";
            await Task.Delay(350);
            CheckPosition("query",0,"返回对局助手");
            if(fixedView) CheckRow("query","现物");
            Press("清除条件");
            await Task.Delay(750);
            CheckPosition("clear",0,"返回对局助手");
            if(!search.IsKeyboardFocusWithin) throw new Exception("clear focus");
            if(fixedView)
            {
                CheckRow("clear","现物");
                if(width<820)
                {
                    var enter=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                        PresentationSource.FromVisual(search)!,0,System.Windows.Input.Key.Enter)
                        {RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
                    search.RaiseEvent(enter);
                    await Task.Delay(200);
                    Press("返回目录");
                    await Task.Delay(550);
                    CheckPosition("directory",0,"返回对局助手");
                    CheckRow("directory","现物");
                }
                else
                {
                    Press("为什么四万对他安全？");
                    await Task.Delay(350);
                    CheckRow("related","舍牌振听");
                    Press("返回「现物」");
                    await Task.Delay(550);
                    CheckRow("restore","现物");
                    CheckPosition("restore",0,"返回对局助手");
                }
                if(width==1440 || width==580) return;
            }
            if(width==760)
            {
                var down=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                    PresentationSource.FromVisual(search)!,0,System.Windows.Input.Key.Down)
                    {RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
                search.RaiseEvent(down);
                var matches=Descendants(pane).OfType<ListBox>().Single();
                await Task.Delay(150);
                Console.WriteLine($"Down handled={down.Handled} list focus={matches.IsKeyboardFocusWithin}");
                if(!down.Handled || !matches.IsKeyboardFocusWithin) throw new Exception("list focus");
                search.Focus();
            }
            search.Text="现";
            await Task.Delay(350);
            CheckPosition("again",0,"返回对局助手");
            if(width==760)
            {
                var args=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                    PresentationSource.FromVisual(search)!,0,System.Windows.Input.Key.Enter)
                    {RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
                search.RaiseEvent(args);
                await Task.Delay(200);
            }
            var extra=Descendants(pane).OfType<Expander>().Where(e=>e.IsVisible).ToArray();
            foreach(var section in extra) section.IsExpanded=true;
            await Task.Delay(200);
            double first=await Move();
            await Task.Delay(500);
            CheckPosition("manual",first);
            bool modern=Descendants(pane).OfType<Button>().Any(b=>Equals(b.Content,"没有现物时怎么看筋？"));
            Press(modern?"没有现物时怎么看筋？":"相关术语　筋");
            await Task.Delay(350);
            CheckPosition("related",0,"返回对局助手");
            Press(modern?"返回「现物」":"返回上一词");
            await Task.Delay(750);
            CheckPosition("back",first);
            if(modern && Descendants(pane).OfType<Expander>().Any(e=>e.IsVisible && !e.IsExpanded)) throw new Exception("lost expander");
            if(modern && !Find("没有现物时怎么看筋？").IsKeyboardFocused) throw new Exception("lost link focus");
            if(search.Text!="现") throw new Exception("lost query");
            Press("返回对局助手");
            await Task.Delay(300);
            CheckPosition("home",0);
            PracticeJournal.Save(home,new("hanchan",1,[new(1,5,"5m",true,"1z",false)])
            {
                Details=[new("normal",90,false,130,1400,["2m","4m","8m","3p","6p","8p","2s","4s","7s","1z","4z","5z","7z","5m"],"5m",["1p"])],
                Rounds=[new("E",1,0,[25000,25000,25000,25000],null,"unknown")]
            });
            tabs.SelectedIndex=1;
            await Task.Delay(250);
            var word=Descendants(pane).OfType<TextBlock>().SelectMany(t=>t.Inlines.OfType<Hyperlink>())
                .Single(l=>new TextRange(l.ContentStart,l.ContentEnd).Text=="摸切");
            typeof(Hyperlink).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(word,null);
            await Task.Delay(200);
            double review=await Move();
            Press("查看完整词条");
            await Task.Delay(750);
            CheckPosition("review article",0,"返回复盘");
            Press("返回复盘");
            await Task.Delay(750);
            CheckPosition("review",review);
            if(modern && !word.IsKeyboardFocused) throw new Exception("lost review focus");
            if(!pane.Status.Contains(Midpoint.OneTurn) || tabs.SelectedIndex!=1) throw new Exception("lost turn");
        }
        finally { window.Close(); }
    }
}
