using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MahjongCodex.App.Unified;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Domain;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

static partial class WindowCheck
{
    static async Task LayoutCheck(string root,string[] rows)
    {
        const BindingFlags hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        var path=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"logs","layout")).FullName,"inspector.jsonl");
        File.WriteAllText(path,"");
        var app=new ClientPages(root);
        var window=app.Window;
        var pane=(PracticePane)typeof(ClientPages).GetField("practice",hidden)!.GetValue(app)!;
        var compare=(ComparisonView)typeof(ClientPages).GetField("comparison",hidden)!.GetValue(app)!;
        var caption=(TextBlock)typeof(PracticePane).GetField("caption",hidden)!.GetValue(pane)!;
        var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fake=new Probe{Gate=gate.Task};
        Func<IClock,JointAnalysis> factory=c=>new(fake,c);
        var failures=new List<string>();
        void Check(bool ok,string message) { if(!ok) failures.Add(message); }
        static void Press(ButtonBase control)=>typeof(ButtonBase).GetMethod("OnClick",hidden)!.Invoke(control,null);
        async Task Until(Func<bool> ready)
        {
            for(int i=0;i<300 && !ready();i++) await Task.Delay(20);
            if(!ready()) throw new Exception("timeout "+pane.Status);
            await Task.Delay(120);
        }
        void Titles(string stage,bool trial=false)
        {
            var visible=Descendants(window).OfType<TextBlock>().Where(t=>t.IsVisible).ToArray();
            int overview=visible.Count(t=>t.Text.StartsWith("本巡概览"));
            int advice=visible.Count(t=>t.Text.StartsWith("本巡建议"));
            Console.WriteLine($"{stage} overview={overview} advice={advice} header={caption.Text}");
            Check(overview==1 && advice==(trial?0:1),stage+" headings");
            if(trial) Check(visible.Count(t=>t.Text=="候选分析")==1,"trial heading");
        }
        List<Rect> Positions(TextBlock block,string expected,string token,bool verbose=true)
        {
            string full=new TextRange(block.ContentStart,block.ContentEnd).Text;
            if(block.Text!=expected || full!=expected) throw new Exception($"changed source {block.Text} / {full}");
            var locations=new List<Rect>();
            for(var p=block.ContentStart;p!=null && p.CompareTo(block.ContentEnd)<0;
                p=p.GetNextContextPosition(LogicalDirection.Forward))
            {
                if(p.GetPointerContext(LogicalDirection.Forward)!=TextPointerContext.Text) continue;
                string run=p.GetTextInRun(LogicalDirection.Forward);
                for(int i=0;i<run.Length;i++)
                    locations.Add(p.GetPositionAtOffset(i)!.GetCharacterRect(LogicalDirection.Forward));
            }
            int index=expected.IndexOf(token,StringComparison.Ordinal);
            if(index<0 || locations.Count!=expected.Length) throw new Exception("missing "+token);
            var group=locations.GetRange(index,token.Length);
            if(verbose || !group.All(p=>Math.Abs(p.Y-group[0].Y)<1)) Console.WriteLine($"measure {token} {block.ActualWidth:F1}x{block.ActualHeight:F1} DIP "+
                string.Join(" ",group.Select((p,i)=>$"{token[i]}({p.X:F1},{p.Y:F1})")));
            Check(group.All(p=>Math.Abs(p.Y-group[0].Y)<1),"split "+token);
            Check(locations.All(p=>p.X>=-1 && p.X<block.ActualWidth+1 && p.Y>=-1 && p.Bottom<=block.ActualHeight+1),"clip "+token);
            return locations;
        }
        window.WindowStartupLocation=WindowStartupLocation.Manual;
        window.Left=SystemParameters.VirtualScreenLeft-4000;
        window.Top=SystemParameters.VirtualScreenTop-3000;
        window.ShowActivated=false;
        window.ShowInTaskbar=false;
        window.Show();
        Task? monitor=null;
        try
        {
            await Task.Delay(150);
            var content=(FrameworkElement)window.Content;
            if(Midpoint.ReviewFix)
            {
                PracticeJournal.Save(root,new("hanchan",1,[new(1,5,"5m",true,"5m",true),
                    new(1,10,"5m",false,"5m",true),new(1,15,"1z",false,"5m",true),new(1,20,"2s",false,null,null)]));
                var tabs=(TabControl)window.FindName("Surface");
                tabs.SelectedIndex=1;
                await Task.Delay(120);
                void SelectReview(PracticePane view)
                {
                    ((ComboBox)typeof(PracticePane).GetField("hands",hidden)!.GetValue(view)!).SelectedIndex=1;
                    ((ComboBox)typeof(PracticePane).GetField("filter",hidden)!.GetValue(view)!).SelectedIndex=1;
                    Press((Button)typeof(PracticePane).GetField("next",hidden)!.GetValue(view)!);
                }
                SelectReview(pane);
                bool grouped=caption.Parent.GetType().GetMethod("TrackReviewTitle",hidden)!=null;
                Console.WriteLine("review phrase grouping="+grouped);
                var sample120=new ClientPages(root);
                var screen=(FrameworkElement)sample120.Window.Content;
                var offscreen=(PracticePane)typeof(ClientPages).GetField("practice",hidden)!.GetValue(sample120)!;
                ((TabControl)sample120.Window.FindName("Surface")).SelectedIndex=1;
                SelectReview(offscreen);
                void Inspect(PracticePane view,FrameworkElement page,string tag,bool multi,bool wide)
                {
                    string title=multi ? "逐巡复盘     /     记录 #2 · 全场27次舍牌中，23次有同巡参考，12次与参考不同" :
                        "逐巡复盘     /     记录 #1 · 全场4次舍牌中，3次有同巡参考，2次与参考不同";
                    var block=(TextBlock)typeof(PracticePane).GetField("caption",hidden)!.GetValue(view)!;
                    var scale=VisualTreeHelper.GetDpi(block);
                    if(view==offscreen && scale.PixelsPerInchX!=120)
                        throw new Exception($"wrong offscreen DPI {scale.PixelsPerInchX}, page {VisualTreeHelper.GetDpi(page).PixelsPerInchX}");
                    Check(block.FontSize==29 && block.FontWeight==FontWeights.Bold && block.ActualWidth>0,"review font and visibility");
                    var tokens=multi ? new[]{"27次","23次","12次"} : new[]{"4次","3次","2次"};
                    foreach(var token in tokens.Take(2)) Positions(block,title,token,false);
                    var coords=Positions(block,title,tokens[2],false);
                    string phrase=tokens[2]+"与参考不同";
                    var tail=coords.TakeLast(phrase.Length).ToList();
                    Console.WriteLine($"review {tag} {page.RenderSize} dpi={scale.PixelsPerInchX} {phrase} width={block.ActualWidth:F1} y="+
                        string.Join("/",tail.Select(p=>p.Y.ToString("F1"))));
                    if(grouped)
                    {
                        Check(tail.All(p=>Math.Abs(p.Y-tail[0].Y)<1),"split "+tag+" "+phrase);
                        if(wide && !multi) Check(tail[^1].Y==coords[0].Y,"unnecessary break "+tag);
                    }
                    if(!multi)
                    {
                        var info=(TextBlock)typeof(PracticePane).GetField("info",hidden)!.GetValue(view)!;
                        foreach(string token in new[]{"1局","3次","2条","共2条"})
                            Positions(info,"第1局 · 本局第3次舍牌 · 第2条分歧，共2条。",token,false);
                    }
                    var image=new RenderTargetBitmap((int)Math.Round(page.ActualWidth*scale.DpiScaleX),
                        (int)Math.Round(page.ActualHeight*scale.DpiScaleY),scale.PixelsPerInchX,scale.PixelsPerInchY,PixelFormats.Pbgra32);
                    image.Render(page);
                    var encoder=new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(image));
                    using var output=File.Create(Path.Combine(root,$"review-{tag}-{scale.PixelsPerInchX}-{tokens[2]}.png"));
                    encoder.Save(output);
                }
                foreach(bool multi in new[]{false,true})
                {
                    if(multi)
                    {
                        long slot=PracticeJournal.Save(root,new("hanchan",1,Enumerable.Range(1,27)
                            .Select(i=>new PracticeDiscard(1,i,"5m",true,i<=12?"1z":i<=23?"5m":null,
                                i<=23?i>12:null)).ToArray()));
                        pane.History(slot);
                        offscreen.History(slot);
                    }
                    foreach(var (w,h,outer) in new[]{(580,740,false),(760,720,false),(1120,760,false),(1440,900,false),(1120,760,true)})
                    {
                        window.Width=outer?w:window.Width+w-content.ActualWidth;
                        window.Height=outer?h:window.Height+h-content.ActualHeight;
                        await Task.Delay(160);
                        content.UpdateLayout();
                        if(outer) Check(window.Width==w && window.Height==h,"outer review size");
                        else Check(Math.Round(content.ActualWidth)==w && Math.Round(content.ActualHeight)==h,"review viewport");
                        string tag=outer?"outer1120":"client"+w;
                        Inspect(pane,content,tag,multi,w==1440);
                        // Offscreen has no nonclient frame. Repeat the actual measured client area.
                        var size=outer ? content.RenderSize : new Size(w,h);
                        screen.Measure(size);
                        screen.Arrange(new Rect(size));
                        screen.UpdateLayout();
                        // Apply DPI after the page template has attached the actual review controls.
                        VisualTreeHelper.SetRootDpi(screen,new DpiScale(1.25,1.25));
                        screen.Measure(size);
                        screen.Arrange(new Rect(size));
                        screen.UpdateLayout();
                        Inspect(offscreen,screen,"off-"+tag,multi,w==1440);
                    }
                }
                tabs.SelectedIndex=0;
                await Task.Delay(120);
            }
            window.Width=1120;
            window.Height=760;
            await Task.Delay(250);
            Console.WriteLine($"viewport={content.RenderSize} dpi={VisualTreeHelper.GetDpi(content).PixelsPerInchX}");
            monitor=(Task)typeof(PracticePane).GetMethod("RunAsync",hidden)!.Invoke(pane,[null,path,"hanchan",factory])!;
            File.AppendAllLines(path,rows.Take(3));
            await Until(()=>pane.Rows==3);
            Check(!caption.Text.Contains("本巡概览") && fake.Count==0,"waiting");
            File.AppendAllLines(path,[rows[3]]);
            await Until(()=>fake.Count==1 && pane.Status.Contains("Codex 分析中"));
            Titles("pending");
            gate.SetResult();
            await Until(()=>compare.DataContext is ComparisonModel pair && (pair.Comparison.Contains("多10张") || pair.Explanation.Contains("多10张")));
            Press((ToggleButton)compare.FindName("Versus"));
            await Task.Delay(200);
            Titles("split");
            var model=(ComparisonModel)compare.DataContext;
            bool revised=model.Explanation.Contains("多10张");
            var expected=revised ? model.Explanation : model.Comparison;
            var host=(ContentControl)compare.FindName(revised?"ExplanationBody":"DifferenceBody");
            var body=Descendants(host).OfType<TextBlock>().Single(t=>t.IsVisible && t.Text.Contains("多10张"));
            var difference=(ContentControl)compare.FindName("DifferenceBody");
            void MeasureBodies()
            {
                Positions(body,expected,"多10张。");
                if(!revised) return;
                var expanded=Descendants(difference).OfType<TextBlock>().Single(t=>t.IsVisible && t.Text==model.Comparison);
                foreach(string token in new[]{"24种","86张","21种","76张"})
                    Positions(expanded,model.Comparison,token);
            }
            Console.WriteLine(expected+" / "+model.Comparison);
            Console.WriteLine($"outer={window.Width}x{window.Height} client={content.RenderSize}");
            MeasureBodies();
            body.BringIntoView();
            await Task.Delay(150);
            var dpi=VisualTreeHelper.GetDpi(content);
            int px=(int)Math.Round(content.ActualWidth*dpi.DpiScaleX);
            int py=(int)Math.Round(content.ActualHeight*dpi.DpiScaleY);
            var bitmap=new RenderTargetBitmap(px,py,dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);
            bitmap.Render(content);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create(Path.Combine(root,"outer1120.png"))) png.Save(output);
            Console.WriteLine($"client pixels={px}x{py}");
            foreach(int width in new[]{1120,1100,1088,1076,1064,1056})
            {
                window.Width+=width-content.ActualWidth;
                await Task.Delay(120);
                Console.WriteLine($"viewport={content.RenderSize}");
                MeasureBodies();
            }
            var originalSize=body.RenderSize;
            var term=body.Inlines.OfType<Hyperlink>().Single(l=>new TextRange(l.ContentStart,l.ContentEnd).Text=="进张上限");
            var brief=(StackPanel)typeof(PracticePane).GetField("brief",hidden)!.GetValue(pane)!;
            typeof(Hyperlink).GetMethod("OnClick",hidden)!.Invoke(term,null);
            Check(brief.Children.Count==1,"click");
            await Task.Delay(120);
            MeasureBodies();
            Check(originalSize==body.RenderSize,"resized on click");
            Press(Descendants(brief).OfType<Button>().Single(b=>Equals(b.Content,"收起")));
            Check(brief.Children.Count==0,"close");
            term.Focus();
            term.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(body)!,0,Key.Enter)
                {RoutedEvent=Keyboard.KeyDownEvent});
            Check(brief.Children.Count==1,"Enter");
            term.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(body)!,0,Key.Escape)
                {RoutedEvent=Keyboard.PreviewKeyDownEvent});
            Check(brief.Children.Count==0 && term.IsKeyboardFocused,"Escape focus");
            await Task.Delay(120);
            MeasureBodies();
            Check(originalSize==body.RenderSize,"resized on Escape");
            var sample=(Func<string,FrameworkElement>)window.FindResource("MahjongCodex.TermText");
            var desk=(StackPanel)pane.Content;
            foreach(string token in new[]{"86张","21种","5,200点","12番","30符","10巡","3次","2局","3秒","250ms","45.5%"})
            {
                string text="手切东后最多还有"+token+"，其余请看本巡建议。";
                var item=sample(text);
                item.Width=144;
                desk.Children.Add(item);
                content.UpdateLayout();
                var block=Descendants(item).OfType<TextBlock>().First();
                Positions(block,text,token+"，");
                desk.Children.Remove(item);
            }
            void Sweep(string multi,params string[] tokens)
            {
                var many=sample(multi);
                desk.Children.Add(many);
                double ratio=1;
                int worst=0;
                for(int w=118;w<=488;w+=5)
                {
                    many.Width=w;
                    many.Measure(new Size(w,double.PositiveInfinity));
                    many.Arrange(new Rect(0,0,w,many.DesiredSize.Height));
                    var block=Descendants(many).OfType<TextBlock>().Single();
                    if(block.ActualWidth/w<ratio){ ratio=block.ActualWidth/w; worst=w; }
                    foreach(var token in tokens) Positions(block,multi,token,false);
                }
                Console.WriteLine($"sweep {multi} min fill={ratio:P1} at {worst}");
                desk.Children.Remove(many);
            }
            Sweep("打出五万有21种进张，最多还有76张。手切东有24种进张，最多还有86张。","21种","76张","24种","86张");
            Sweep("本巡估计可得5,200点，危险度12.5%，按30符3番计算。已过3秒，共有2次。","5,200点","12.5%","30符","3番","3秒","2次");
            Sweep("手切东后最多还有86张有效进张，摸切五万后最多还有76张。两种打法相差10张。","86张","76张","10张");
            Sweep("当前有25,000点，距离上一名还差5,200点。","25,000点","5,200点");
            Sweep("打出后为5向听，有21种有效进张，最多还有76张。","5向听","21种","76张");
            Press((ToggleButton)compare.FindName("AllRows"));
            await Task.Delay(120);
            Press(Descendants(compare).OfType<Button>().Single(b=>b.DataContext is ComparisonRow r &&
                r.Tile?.Code=="5m" && r.Selection.Action.Kind=="discard"));
            await Task.Delay(120);
            Titles("trial",true);
            Check(compare.DataContext is ComparisonModel {Trial:true,Focus.Facts.UnseenUpper:76},"trial value");
            Press(Descendants(compare).OfType<Button>().Single(b=>Equals(b.Content,"返回首选")));
            await Task.Delay(120);
            Check(compare.DataContext is ComparisonModel {Trial:false,Focus.Facts.UnseenUpper:86},"primary value");
            File.AppendAllLines(path,[rows[4]]);
            await Until(()=>pane.Status.Contains("上一巡"));
            Check(!caption.Text.Contains("本巡概览") && fake.Count==1 && compare.DataContext==null,"discard");
            Console.WriteLine($"requests={fake.Count} failures={string.Join(", ",failures)}");
            if(failures.Count>0) throw new Exception("layout");
        }
        finally
        {
            if(monitor!=null)
            {
                (typeof(PracticePane).GetField("stop",hidden)!.GetValue(pane) as CancellationTokenSource)?.Cancel();
                await monitor.WaitAsync(TimeSpan.FromSeconds(4));
            }
            window.Close();
        }
    }
}
