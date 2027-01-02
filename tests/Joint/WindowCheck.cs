using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Input;
using MahjongCodex.Domain;
using MahjongCodex.Practice;

static partial class WindowCheck
{
    public static Task Run(string root,string[] rows,bool library=false,bool layout=false)
    {
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(() =>
        {
            // WPF keyboard focus is shared by windows in the interactive session.
            // Serialize only synthetic window probes, including copies of another build.
            using var focus=new Mutex(false,@"Local\MahjongCodex.CheckJoint.WindowFocus");
            try
            {
                if(!focus.WaitOne(TimeSpan.FromMinutes(2)))
                {
                    done.SetException(new TimeoutException("Timed out waiting for the WPF probe focus lock."));
                    return;
                }
            }
            catch(AbandonedMutexException) { /* The OS transferred ownership to this thread. */ }
            try { RunDispatcher(); }
            finally { focus.ReleaseMutex(); }
        });

        void RunDispatcher()
        {
            var dispatcher=Dispatcher.CurrentDispatcher;
            dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    if(layout) await LayoutCheck(root,rows);
                    else if(library)
                    {
                        await ScrollChecks(root,1120,760);
                        await ScrollChecks(root,760,720);
                        if(typeof(PracticePane).GetMethod("RevealResult",BindingFlags.Instance|BindingFlags.NonPublic)!=null)
                        {
                            await ScrollChecks(root,580,740);
                            await ScrollChecks(root,1440,900);
                        }
                    }
                    else await Show(root,rows);
                    done.SetResult();
                }
                catch(Exception e) { done.SetException(e); }
                finally { dispatcher.InvokeShutdown(); }
            });
            Dispatcher.Run();
        }
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
        {
            var child=VisualTreeHelper.GetChild(node,i);
            yield return child;
            foreach(var item in Descendants(child)) yield return item;
        }
    }

    static async Task Show(string root,string[] rows)
    {
        var path=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"logs","window")).FullName,"inspector.jsonl");
        File.WriteAllText(path,"");
        if(typeof(MahjongCodex.App.App).GetProperty("LogClient",BindingFlags.Static|BindingFlags.NonPublic)?.GetValue(null) is not true)
            throw new Exception("wrong startup mode");
        var app=new MahjongCodex.App.Unified.ClientPages(root);
        var window=app.Window;
        window.WindowStartupLocation=WindowStartupLocation.Manual;
        window.Left=SystemParameters.VirtualScreenLeft-4000;
        window.Top=SystemParameters.VirtualScreenTop-3000;
        window.ShowActivated=false;
        window.ShowInTaskbar=false;
        var pane=(PracticePane)typeof(MahjongCodex.App.Unified.ClientPages)
            .GetField("practice",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(app)!;
        var panel=(MahjongCodex.Desktop.MainPanel.PanelModel)window.DataContext;
        window.Show();
        try
        {
            new AkagiSetup(Logs:Path.Combine(root,"logs")).Save(root);
            await Task.Delay(120);
            async Task Resize(int width,int height)
            {
                var content=(FrameworkElement)window.Content;
                window.Width+=width-content.ActualWidth;
                window.Height+=height-content.ActualHeight;
                await Task.Delay(120);
                content.UpdateLayout();
                if(Math.Round(content.ActualWidth)!=width || Math.Round(content.ActualHeight)!=height)
                    throw new Exception("unexpected viewport "+content.RenderSize);
                Console.WriteLine($"viewport {content.RenderSize} DPI {VisualTreeHelper.GetDpi(content).PixelsPerInchX}");
            }
            await Resize(1440,900);
            var buttons=Descendants(pane).OfType<System.Windows.Controls.Button>().ToArray();
            void Click(string title)=>buttons.Single(b=>Equals(b.Content,title))
                .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Click("开始分析   →");
            if(pane.Busy || !pane.Status.Contains("请先刷新")) throw new Exception("missing selection");
            Click("刷新会话");
            await Task.Delay(120);
            var picker=Descendants(pane).OfType<System.Windows.Controls.ComboBox>()
                .Single(c=>c.SelectedItem is System.Windows.Controls.ComboBoxItem);
            if(((System.Windows.Controls.ComboBoxItem)picker.SelectedItem).ToolTip as string!=path || pane.Busy)
                throw new Exception("log discovery "+pane.Status);
            Capture("selected");
            // Route synthetic key events only through the owned WPF tree.
            void KeyPress(UIElement target,Key key)
            {
                var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(target)!,0,key)
                    {RoutedEvent=Keyboard.PreviewKeyDownEvent};
                target.RaiseEvent(e);
                if(!e.Handled) throw new Exception("key not handled "+key);
            }
            Click("麻将知识库");
            await Task.Delay(150);
            Capture("dictionary-wide");
            await Resize(580,740);
            var search=Descendants(pane).OfType<System.Windows.Controls.TextBox>().Single();
            search.Text="genbutsu";
            await Task.Delay(100);
            Capture("dictionary-query");
            KeyPress(search,Key.Enter);
            await Task.Delay(100);
            var favorite=Descendants(pane).OfType<System.Windows.Controls.Button>().Single(b=>Equals(b.Content,"收藏词条"));
            if(!favorite.IsVisible || search.IsVisible) throw new Exception("narrow article");
            Capture("dictionary-narrow");
            KeyPress(favorite,Key.Escape);
            await Task.Delay(100);
            if(!search.IsVisible || search.Text!="genbutsu") throw new Exception("lost query");
            if(typeof(PracticePane).GetField("outside",BindingFlags.NonPublic|BindingFlags.Instance)!=null)
            {
                foreach(var (word,key) in new[]{("立直","riichi"),("有效进张","ukeire"),("振听","furiten"),("顺位","juni"),("平和","pinfu")})
                {
                    search.Text=word;
                    KeyPress(search,Key.Enter);
                    await Task.Delay(150);
                    if(!Descendants(pane).OfType<System.Windows.Controls.TextBlock>().Any(x=>x.IsVisible && x.Text==word))
                        throw new Exception("not open "+word);
                    if(word=="振听" && Midpoint.FinalCopy)
                    {
                        const string label="你打的二索被碰";
                        var tag=Descendants(pane).OfType<System.Windows.Controls.TextBlock>()
                            .Single(x=>x.IsVisible && x.Text.StartsWith(label,StringComparison.Ordinal));
                        if(tag.Text==label && tag.ActualHeight>=30) throw new Exception("wrapped furiten "+tag.ActualHeight);
                        double Measure(string text)
                        {
                            var sample=new System.Windows.Controls.TextBlock { Text=text,FontSize=15,
                                FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap };
                            sample.Measure(new Size(130.29,double.PositiveInfinity));
                            return sample.DesiredSize.Height;
                        }
                        var before=Measure("你打出的二索被碰走");
                        var after=Measure(label);
                        if(before<=after || after!=Measure("走")) throw new Exception("furiten line count");
                        Console.WriteLine($"furiten 130.29 DIP {before}->{after}, rendered {tag.Text} {tag.ActualHeight}");
                    }
                    Capture("dictionary-"+key);
                    if(word=="平和")
                    {
                        pane.LayoutTransform=new ScaleTransform(1.25,1.25);
                        await Task.Delay(180);
                        Capture("dictionary-pinfu-125");
                        pane.LayoutTransform=Transform.Identity;
                        await Task.Delay(100);
                    }
                    KeyPress(Descendants(pane).OfType<System.Windows.Controls.Button>().Single(b=>Equals(b.Content,"收藏词条")),Key.Escape);
                    await Task.Delay(120);
                }
            }
            KeyPress(search,Key.Escape);
            await Resize(1440,900);
            if(!picker.IsVisible || picker.SelectedItem==null) throw new Exception("lost session");
            Console.WriteLine("PASS dictionary Enter, Escape, original selection");
            var source=AkagiSetup.Load(root).Sessions(root).Single(s=>s.Path==path);
            var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var fake=new Probe { Gate=gate.Task };
            Func<IClock,JointAnalysis> factory=c=>new(fake,c);
            var method=typeof(PracticePane).GetMethod("RunAsync",BindingFlags.Instance|BindingFlags.NonPublic)!;
            var monitor=(Task)method.Invoke(pane,[source,path,"hanchan",factory])!;
            File.AppendAllLines(path,rows.Take(4));
            bool Highlighted()=>panel.Tiles.Any(t=>t.Mark==MahjongCodex.Desktop.Theme.TileMark.Primary);
            for(int i=0;i<130 && (fake.Count==0 || !Highlighted());i++) await Task.Delay(20);
            if(fake.Count!=1 || !pane.Status.Contains("Codex 分析中") || !pane.Status.Contains("Akagi 参考 ·")
                || panel.Origin!="建议来自 Akagi" || !Highlighted()) throw new Exception("pending "+pane.Status);
            Capture("pending");
            await Task.Delay(6100);
            if(!panel.HasTurn || !Highlighted() || panel.Origin!="建议来自 Akagi")
                throw new Exception("Akagi disappeared without an action");
            Capture("six-seconds");
            gate.SetResult();
            for(int i=0;i<150 && panel.Origin!="建议来自 Codex";i++) await Task.Delay(20);
            var both=pane.Status;
            if(!both.Contains("Akagi 参考 · 摸切 5万") || !both.Contains("Codex · 手切 东"))
                throw new Exception("both "+both);
            for(int i=0;i<50 && !panel.HasTurn;i++) await Task.Delay(20);
            await Task.Delay(450);
            if(!panel.HasPosition || !panel.ShowMatrix || panel.Origin!="建议来自 Codex" ||
                !panel.Tiles.Any(t=>t.Mark==MahjongCodex.Desktop.Theme.TileMark.Primary))
                throw new Exception("panel "+panel.Status+" "+panel.Origin+" "+panel.Recommendation);
            void Capture(string name)
            {
                var content=(FrameworkElement)window.Content;
                content.UpdateLayout();
                var image=new RenderTargetBitmap((int)Math.Round(content.ActualWidth),(int)Math.Round(content.ActualHeight),96,96,PixelFormats.Pbgra32);
                var canvas=new DrawingVisual();
                using(var dc=canvas.RenderOpen()) dc.DrawRectangle(window.Background,null,new Rect(content.RenderSize));
                image.Render(canvas);
                image.Render(content);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var file=File.Create(Path.Combine(root,name+".png"));
                encoder.Save(file);
            }
            Capture("joint");
            await Resize(1120,760);
            Capture("compact");
            await Resize(1440,900);
            File.AppendAllLines(path,[rows[4]]);
            await Task.Delay(230);
            if(panel.HasTurn || Highlighted() || !pane.Status.Contains("上一巡 · 仅供回看    "+both)) throw new Exception("history "+pane.Status);
            Capture("previous");
            string Event(int ts,string kind,int actor,string tile)=>System.Text.Json.JsonSerializer.Serialize(new {
                kind="mjai_event",ts_ms=ts,@event=new {type=kind,actor,pai=tile,tsumogiri=kind=="dahai"}
            });
            File.AppendAllLines(path,[Event(1300,"tsumo",1,"?"),Event(1400,"dahai",1,"9s")]);
            await Task.Delay(250);
            if(Highlighted() || !pane.Status.Contains("上一巡 · 仅供回看    "+both)) throw new Exception("opponent "+pane.Status);
            File.AppendAllLines(path,[Event(1500,"tsumo",2,"?"),Event(1600,"dahai",2,"9s"),
                Event(1700,"tsumo",3,"?"),Event(1800,"dahai",3,"9s"),Event(1900,"tsumo",0,"4p")]);
            await Task.Delay(350);
            if(!panel.HasTurn || Highlighted() || !pane.Status.Contains("上一巡 · 仅供回看    "+both))
                throw new Exception("previous missing before next recommendation "+pane.Status);
            var second=rows[3].Replace("5m","4p").Replace("1135","1950");
            File.AppendAllLines(path,[second]);
            for(int i=0;i<150 && panel.Origin!="建议来自 Codex";i++) await Task.Delay(20);
            if(panel.Origin!="建议来自 Codex" || !Highlighted() ||
                !pane.Status.StartsWith("Akagi 参考 · 摸切 4筒") || !pane.Status.Contains("上一巡 · 仅供回看    "+both))
                throw new Exception("two turns "+pane.Status);
            Capture("two-turns");
            await Resize(1120,760);
            Capture("two-turns-compact");
            await Resize(1440,900);
            File.AppendAllLines(path,[Event(2000,"dahai",0,"4p")]);
            await Task.Delay(240);
            if(panel.HasTurn || Highlighted() || pane.Status.Contains("摸切 5万") || !pane.Status.Contains("上一巡 · 仅供回看    Akagi 参考 · 摸切 4筒"))
                throw new Exception("second discard "+pane.Status);
            Console.WriteLine("PASS immediate Akagi, both, opponents, two simultaneous results, discard rotation");
            var run=(CancellationTokenSource)typeof(PracticePane).GetField("stop",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(pane)!;
            run.Cancel();
            await monitor.WaitAsync(TimeSpan.FromSeconds(4));
            if(panel.HasPosition || pane.Busy) throw new Exception("not stopped");
            pane.Lobby();
            if(!pane.IsVisible) throw new Exception("lobby not restored");
            MahjongCodex.Replay.PracticeJournal.Save(root,new("hanchan",1,[new(1,5,"5m",true,"1z",false)])
            {
                Details=[new("normal",90,false,130,1400,["2m","4m","8m","3p","6p","8p","2s","4s","7s","1z","4z","5z","7z","5m"],"5m",["1p"])],
                Rounds=[new("E",1,0,[25000,25000,25000,25000],null,"unknown")]
            });
            var tabs=(System.Windows.Controls.TabControl)window.FindName("Surface");
            foreach(var i in new[]{1,2,0,2,1,0})
            {
                tabs.SelectedIndex=i;
                await Task.Delay(80);
                if(i==1 && !pane.Status.Contains(Midpoint.OneTurn)) throw new Exception("review "+pane.Status);
                Capture("tab"+i);
                if(i!=0)
                {
                    var node=(FrameworkElement)tabs.Template.FindName("EmbeddedPage",tabs);
                    foreach(var expander in Descendants(node).OfType<System.Windows.Controls.Expander>().Take(1))
                    {
                        expander.IsExpanded=true;
                        await Task.Delay(70);
                        Capture("expanded"+i);
                    }
                }
            }
            // Let the second decision finish first. Arrival of the older answer must
            // repaint only the previous text, even when no further log rows arrive.
            var lateGate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var slow=new Probe { Gate=lateGate.Task };
            var quick=new Probe();
            Func<IClock,JointAnalysis> parallel=c=>new(slow,quick,c);
            var latePath=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"logs","late")).FullName,"inspector.jsonl");
            File.WriteAllText(latePath,"");
            var late=(Task)method.Invoke(pane,[null,latePath,"hanchan",parallel])!;
            File.AppendAllLines(latePath,rows.Take(4));
            for(int i=0;i<120 && slow.Count==0;i++) await Task.Delay(20);
            if(slow.Count!=1) throw new Exception("late first request");
            File.AppendAllLines(latePath,[rows[4],Event(1300,"tsumo",1,"?"),Event(1400,"dahai",1,"9s"),
                Event(1500,"tsumo",2,"?"),Event(1600,"dahai",2,"9s"),Event(1700,"tsumo",3,"?"),
                Event(1800,"dahai",3,"9s"),Event(1900,"tsumo",0,"4p"),second]);
            for(int i=0;i<140 && panel.Origin!="建议来自 Codex";i++) await Task.Delay(20);
            if(quick.Count!=1 || panel.Origin!="建议来自 Codex" || !pane.Status.Contains("上一巡 · 仅供回看    Akagi 参考 · 摸切 5万"))
                throw new Exception("late second request "+pane.Status);
            string current=pane.Status.Split('\n')[0];
            var choice=panel.Recommendation;
            Capture("previous-pending");
            lateGate.SetResult();
            for(int i=0;i<140 && !pane.Status.Contains("上一巡 · 仅供回看    "+both);i++) await Task.Delay(20);
            if(!pane.Status.Contains("上一巡 · 仅供回看    "+both) || pane.Status.Split('\n')[0]!=current ||
                panel.Recommendation!=choice || panel.Origin!="建议来自 Codex" || !Highlighted())
                throw new Exception("cross-turn overwrite "+pane.Status);
            Capture("late-answer");
            Console.WriteLine("PASS late previous text repaints without changing current suggestion");
            ((CancellationTokenSource)typeof(PracticePane).GetField("stop",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(pane)!).Cancel();
            await late.WaitAsync(TimeSpan.FromSeconds(4));
            pane.Lobby();
            var local=(Task)method.Invoke(pane,[null,path,"east_only",null])!;
            await Task.Delay(200);
            if(panel.HasTurn || panel.HasPosition) throw new Exception("old rows replayed");
            File.AppendAllLines(path,rows.Take(3));
            for(int i=0;i<120 && !panel.HasTurn;i++) await Task.Delay(20);
            await Task.Delay(6150);
            if(!panel.HasTurn || Highlighted()) throw new Exception("waiting for delayed reference");
            File.AppendAllLines(path,[rows[3]]);
            for(int i=0;i<120 && !Highlighted();i++) await Task.Delay(20);
            if(!panel.HasTurn || !panel.Origin.Contains("Akagi") || fake.Count!=2)
                throw new Exception("local "+panel.Origin+" "+pane.Status);
            Capture("local");
            await Task.Delay(250);
            File.AppendAllLines(path,[rows[4]]);
            await Task.Delay(350);
            if(!panel.HasPosition || panel.HasTurn || Highlighted() || !pane.Status.Contains("摸切 5万"))
                throw new Exception("discard "+pane.Status);
            Capture("after-discard");
            var saved=(MahjongCodex.Replay.PracticeGame)typeof(Session).GetMethod("Snapshot",BindingFlags.Instance|BindingFlags.NonPublic)!
                .Invoke(pane.Current,null)!;
            var slot=MahjongCodex.Replay.PracticeJournal.Save(root,saved);
            var loaded=MahjongCodex.Replay.PracticeJournal.Open(root,slot)!;
            if(loaded.Details![0] is not {UntilAction:true,Expired:false,MatchMs:>=6000,DisplayMs:>=6000} ||
               !loaded.Operations!.Any(o=>o is {UntilAction:true,MatchMs:>=6000,DisplayMs:>=6000}))
                throw new Exception("long decision archive");
            Console.WriteLine("PASS delayed Akagi and Codex before action, discard revoked highlight, journal roundtrip");
            ((CancellationTokenSource)typeof(PracticePane).GetField("stop",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(pane)!).Cancel();
            await local.WaitAsync(TimeSpan.FromSeconds(4));
            if(panel.HasPosition || pane.Busy) throw new Exception("local stop");
            pane.Lobby();
            var fast=(Task)method.Invoke(pane,[null,path,"east_only",null])!;
            File.AppendAllLines(path,rows.Select(x=>x.Replace("\"ts_ms\":1","\"ts_ms\":2")));
            await Task.Delay(450);
            if(!panel.HasPosition || panel.HasTurn || Highlighted() || !pane.Status.Contains("摸切 5万"))
                throw new Exception("fast discard "+pane.Status);
            Console.WriteLine("PASS same-batch reaction and discard");
            ((CancellationTokenSource)typeof(PracticePane).GetField("stop",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(pane)!).Cancel();
            await fast.WaitAsync(TimeSpan.FromSeconds(4));
            window.Close();
        }
        finally { if(window.IsVisible) window.Close(); }
    }
}
