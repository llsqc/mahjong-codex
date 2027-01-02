using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using MahjongCodex.App.Unified;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

static partial class Midpoint
{
    internal static bool ReviewFix=>typeof(PracticePane).GetMethod("ReviewFuriten",BindingFlags.Static|BindingFlags.NonPublic)!=null;
    internal static bool FinalCopy=>typeof(PracticePane).GetMethod("LogConsent",BindingFlags.Static|BindingFlags.NonPublic)!=null;
    internal static string OneTurn=>FinalCopy?"本局第1次舍牌 · 全场第1次，共1次。":"1 / 1";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static T Field<T>(object o,string name)=>(T)o.GetType().GetField(name,Hidden)!.GetValue(o)!;
    static object? Call(object o,string name,params object?[] args)=>o.GetType().GetMethod(name,Hidden)!.Invoke(o,args);
    static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }

    public static Task Run(string root,string[] rows,bool library)
    {
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>
        {
            var dispatcher=Dispatcher.CurrentDispatcher;
            dispatcher.InvokeAsync(async ()=>
            {
                try
                {
                    if(library) Library(root);
                    else foreach(string mode in new[]{"early","late","overlap"})
                        await Exercise(Path.Combine(root,mode),rows,mode);
                    Console.WriteLine("PASS offscreen "+root);
                    done.SetResult();
                }
                catch(Exception e) { done.SetException(e); }
                finally { dispatcher.InvokeShutdown(); }
            });
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    static IEnumerable<T> Walk<T>(DependencyObject root)
    {
        if(root is T item) yield return item;
        foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach(var descendant in Walk<T>(child)) yield return descendant;
    }

    static void Click(PracticePane pane,string title)=>Walk<Button>(pane).Single(x=>Equals(x.Content,title))
        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    static IEnumerable<Button> Buttons(DependencyObject node)
    {
        if(node is Button button) yield return button;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            foreach(var child in Buttons(VisualTreeHelper.GetChild(node,i))) yield return child;
    }

    // Raising ClickEvent alone bypasses ButtonBase's bound ICommand execution.
    static void Press(ButtonBase button)
    {
        Check(button.IsEnabled && button.Visibility==Visibility.Visible,"button not available");
        typeof(ButtonBase).GetMethod("OnClick",Hidden)!.Invoke(button,null);
    }

    static void Lookup(TextBlock block,string word)
    {
        var link=block.Inlines.OfType<Hyperlink>().Single(l=>new TextRange(l.ContentStart,l.ContentEnd).Text==word);
        typeof(Hyperlink).GetMethod("OnClick",Hidden)!.Invoke(link,null);
    }

    static async Task Exercise(string root,string[] rows,string mode)
    {
        bool late=mode!="early";
        var path=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"logs","fixture")).FullName,"inspector.jsonl");
        File.WriteAllText(path,"");
        var app=new ClientPages(root);
        var pane=Field<PracticePane>(app,"practice");
        var tabs=(TabControl)app.Window.FindName("Surface");
        Check(tabs.Items.Count==3,"navigation");
        void Layout()
        {
            tabs.Measure(new Size(1120,470));
            tabs.Arrange(new Rect(0,0,1120,470));
            tabs.UpdateLayout();
        }
        Layout();
        var scroll=(ScrollViewer)tabs.Template.FindName("Scroll",tabs);
        var lobby=pane.Content;
        Click(pane,"麻将知识库");
        bool modern=Field<ListBox>(pane,"results").Items.Count==74;
        Click(pane,modern?"没有现物时怎么看筋？":"相关术语　筋");
        Click(pane,modern?"两面":"相关术语　两面");
        Click(pane,modern?"返回「筋」":"返回上一词");
        Check(Walk<TextBlock>(pane).Any(t=>t.Text=="筋"),"back to 筋");
        Click(pane,modern?"返回「现物」":"返回上一词");
        Check(Walk<TextBlock>(pane).Any(t=>t.Text=="现物"),"back to 现物");
        Click(pane,"返回对局助手");
        Check(ReferenceEquals(lobby,pane.Content),"lobby recreated");
        using var cancel=new CancellationTokenSource();
        void Busy(CancellationTokenSource? value)
        {
            typeof(PracticePane).GetField("stop",Hidden)!.SetValue(pane,value);
            Field<System.Action>(pane,"BusyChanged")();
        }
        Busy(cancel);
        Call(pane,"Reset","四人半庄","正在连接","");
        Check(!((TabItem)tabs.Items[1]).IsEnabled && !Walk<Button>(pane).Any(b=>Equals(b.Content,"麻将知识库")),"lock");
        var brief=Field<StackPanel>(pane,"brief");
        var clock=new MonotonicClock(TimeProvider.System);
        var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe=new Probe{Gate=gate.Task};
        var quick=new Probe();
        using var joint=new JointAnalysis(probe,quick,clock);
        await using var session=new Session(path,"hanchan",root,clock);
        DisplaySnapshot snapshot=new();
        using var live=new LivePanel(x=>{snapshot=x; Call(pane,"PublishTimed",x,clock);},clock);
        var comparison=Field<ComparisonView>(app,"comparison");
        var panel=(MahjongCodex.Desktop.MainPanel.PanelModel)app.Window.DataContext;
        ComparisonModel Model()=>(ComparisonModel)comparison.DataContext!;
        async Task View()
        {
            Layout();
            await Dispatcher.Yield(DispatcherPriority.Background);
            Layout();
        }
        async Task Select(string code)
        {
            await View();
            var all=(ToggleButton)comparison.FindName("AllRows");
            if(all.IsChecked!=true) { Press(all); await View(); }
            var row=Buttons(comparison).Single(b=>b.DataContext is ComparisonRow r &&
                r.Tile?.Code==code && r.Selection.Action.Kind=="discard" && b.CommandParameter is TrialSelection);
            Check(row.Command!=null,"missing trial binding");
            Press(row);
            await View();
            Check(panel.HasTrial && Model().Trial && Model().Focus?.Tile?.Code==code,"trial button "+code);
        }
        async Task Return()
        {
            Press(Buttons(comparison).Single(b=>Equals(b.Content,"返回首选")));
            await View();
            Check(!panel.HasTrial && !Model().Trial && Model().Focus?.Primary==true,"reset button");
        }
        void Paint()
        {
            joint.Tick(session);
            Call(session,"RememberAnswers",joint.CurrentAnswer,joint.PreviousResult);
            live.Update(session,joint,false);
            Call(pane,"LiveDesk",PracticeFrames.Live(session,joint));
            Call(pane,"ShowAnalysis",session,joint.Status,true,false,joint.PreviousThinking,joint.PreviousFailure,false);
        }
        async Task Push(IEnumerable<string> input)
        {
            File.AppendAllLines(path,input);
            await session.Poll(default);
            Paint();
        }
        async Task Until(Func<bool> condition)
        {
            for(int i=0;i<300 && !condition();i++) { await Task.Delay(10); Paint(); }
            Check(condition(),"timeout "+pane.Status);
        }
        void Print(string stage)=>Console.WriteLine($"{stage} {clock.Now.TotalMilliseconds:F0}ms requests={joint.Requests} probe={probe.Count+quick.Count} "+
            Field<TextBlock>(pane,"caption").Text+" / "+Field<TextBlock>(pane,"info").Text);
        string Visible()=>Field<TextBlock>(pane,"info").Text;
        Call(pane,"ShowAnalysis",session,null,false,false,false,null,false);
        Check(Visible().Contains("只读"),"log mode");
        Call(pane,"ShowAnalysis",session,null,false,true,false,null,false);
        Check(Visible().Contains("本地 Akagi"),"local mode");
        const string pause="本场联合分析已暂停。接下来只显示 Akagi 的建议。（原因：adapter_failure）";
        if(FinalCopy)
        {
            Call(pane,"ShowAnalysis",session,"本场 Codex 暂停（adapter_failure）· 仅显示 Akagi",true,false,false,null,false);
            Check(Visible()==pause,"paused without suggestion "+Visible());
        }
        await Push(rows.Take(3));
        Check(joint.Requests==0,"unexpected request");
        await Push([rows[3]]);
        Check(PracticeFrames.Live(session,joint).SuggestedIndex==13 && snapshot.Turn is {Primary:not null} turn && turn.Primary==turn.Akagi && joint.Result==null,"first suggestion");
        string Version(string current,string legacy)=>modern?current:legacy;
        Check(Visible()==Version("Akagi 建议摸切五万，Codex 还在分析。","本巡 Akagi 建议摸切五万。Codex 正在分析本巡局面。"),"initial copy");
        Print("Akagi");
        foreach(var (code,copy) in new[]{
            ("Codex 未返回有效建议（timeout）· 仅显示 Akagi","Codex 未能及时返回结果（timeout），本巡仍显示 Akagi 的建议。"),
            ("Codex 未返回有效建议（busy）· 仅显示 Akagi","Codex 未返回有效建议（busy）。本巡仍显示 Akagi 的建议。"),
            ("本场 Codex 暂停（adapter_failure）· 仅显示 Akagi",FinalCopy?pause:"本场 Codex 暂停（adapter_failure）。本场仅显示 Akagi 的建议。")})
        {
            Call(pane,"ShowAnalysis",session,code,true,false,false,null,false);
            Check(Visible()==Version("Akagi 建议摸切五万。"+(code.Contains("timeout")?"Codex 未能在本巡时限内返回结果，当前仍显示 Akagi 的建议。（错误码：timeout）":copy),"本巡 Akagi 建议摸切五万。"+copy),"diagnostic "+Visible());
        }
        Paint();
        Check(!Walk<TextBlock>(pane).Any(t=>t.Text=="常用术语"),"fixed term row");
        Lookup(Field<TextBlock>(pane,"info"),"摸切");
        Check(brief.Children.Count>0 && pane.Busy && !((TabItem)tabs.Items[1]).IsEnabled,"inline");
        await Until(()=>probe.Count==1);
        await Select("2m");
        var firstSelection=Model().Focus!.Selection;
        var firstDraw=Model().Rows.Single(r=>r.Primary).Selection.Action;
        if(late)
        {
            await Push([rows[4]]);
            Check(!panel.HasTrial && comparison.DataContext==null,"trial after discard");
            Print("discard");
        }
        string previous=Version("上一巡仅供回看。当时 Codex 建议手切东，Akagi 建议摸切五万。若手切东，手牌会是五向听，未见的有效进张最多有86张。","上一巡仅供回看。Codex 建议手切东。Akagi 建议摸切五万。手切东后为五向听，最多还有86张有效进张。");
        if(mode=="overlap")
        {
            string Event(int ts,string kind,int actor,string tile)=>System.Text.Json.JsonSerializer.Serialize(new {
                kind="mjai_event",ts_ms=ts,@event=new {type=kind,actor,pai=tile,tsumogiri=kind=="dahai"}
            });
            await Push([Event(1300,"tsumo",1,"?"),Event(1400,"dahai",1,"9s"),
                Event(1500,"tsumo",2,"?"),Event(1600,"dahai",2,"9s"),Event(1700,"tsumo",3,"?"),
                Event(1800,"dahai",3,"9s"),Event(1900,"tsumo",0,"4p"),rows[3].Replace("5m","4p").Replace("1135","1950")]);
            await Until(()=>joint.Result!=null);
            string Current()=>Field<TextBlock>(pane,"info").Text.Split('\n')[0];
            Check(!panel.HasTrial,"trial leaked to next turn");
            Model().Commands.SelectTrial!.Execute(firstSelection);
            Check(!panel.HasTrial,"stale selection");
            Model().Commands.SelectTrial!.Execute(new TrialSelection(Model().Key,firstDraw));
            Check(!panel.HasTrial,"illegal five in next hand");
            await Select("2m");
            var active=Current();
            var decision=joint.Result;
            Lookup(Field<TextBlock>(pane,"info"),"手切");
            gate.SetResult();
            await Until(()=>joint.PreviousResult!=null);
            Print("overlap");
            Check(Model().Trial && Model().Focus?.Tile?.Code=="2m","late previous trial");
            Check(quick.Count==1 && probe.Count==1 && joint.Requests==2 && joint.Result==decision &&
                active==Version("本巡 Codex 建议手切东，Akagi 建议摸切四筒。","本巡 Codex 建议手切东。Akagi 建议摸切四筒。") && Current()==active && brief.Children.Count>0 &&
                Visible().Split('\n')[1]==previous,"late cross-turn");
            Call(pane,"ClearExpired");
            Check(!panel.HasTrial && !panel.HasTurn && comparison.DataContext==null,"expired trial");
            Call(pane,"ShowAnalysis",session,null,false,false,false,null,true);
            Check(brief.Children.Count==0 && Current()==Version("本巡建议已失效，仅供回看。当时 Codex 建议手切东，Akagi 建议摸切四筒。若手切东，手牌会是四向听，未见的有效进张最多有35张。","本巡建议已失效，仅供回看。Codex 建议手切东。Akagi 建议摸切四筒。手切东后为四向听，最多还有35张有效进张。"),"expired");
            // Inject display notes only, after completing the two real synthetic decisions.
            var prop=typeof(Session).GetProperty("Note",Hidden)!;
            var note=prop.GetValue(session)!;
            var codex=note.GetType().GetProperty("Codex")!;
            void Review(string reason,string expected)
            {
                codex.SetValue(note,"Codex · 手切 东    "+reason);
                Call(pane,"ShowAnalysis",session,null,false,false,false,null,true);
                Check(Current()==Version("本巡建议已失效，仅供回看。当时 Codex 建议手切东，Akagi 建议摸切四筒。","本巡建议已失效，仅供回看。Codex 建议手切东。Akagi 建议摸切四筒。")+expected,"review reason "+Current());
            }
            const string defense="对家未确认现物，仍需防范荣和。";
            Review(defense,defense);
            Review("打出1z后向听数为4，改善牌中未见35张（含他家暗手等）。"+defense,
                Version("若手切东，手牌会是四向听，未见的有效进张最多有35张。","手切东后为四向听，最多还有35张有效进张。")+defense);
            const string unknown="舍牌后向听数为未知，另有依据。";
            Review(unknown,unknown);
            if(ReviewFix)
            {
                var prev=typeof(Session).GetProperty("PreviousNote",Hidden)!.GetValue(session)!;
                void Missed(string action,string reason,string expected)
                {
                    string raw=$"Codex · {action}    {reason}";
                    codex.SetValue(note,raw);
                    codex.SetValue(prev,raw);
                    Call(pane,"ShowAnalysis",session,null,false,false,false,null,true);
                    string shown=action.Replace("5万","五万");
                    Check(Visible()==$"本巡建议已失效，仅供回看。当时 Codex 建议{shown}，Akagi 建议摸切四筒。{expected}\n"+
                        $"上一巡仅供回看。当时 Codex 建议{shown}，Akagi 建议摸切五万。{expected}","33 "+Visible());
                    Check(Equals(codex.GetValue(note),raw) && Equals(codex.GetValue(prev),raw) && pane.Status.Contains(raw),"33 raw");
                }
                const string old="放弃荣和后临时振听，自己下次摸牌前不能荣和。";
                const string now="放弃这次荣和会进入临时振听。解除前，所有待牌都不能荣和。";
                const string pon="用5m、5m碰座位2的5m，失去门前状态。";
                const string action="碰 5万  使用 5万 5万";
                const string future="过牌后能否再和、是否失位及最终顺位未知。";
                foreach(var (source,duration,result) in new[]{
                    (old,"临时振听至下次自摸牌",now),
                    ("放弃荣和后立直振听，本局不能再荣和。","立直振听至本局结束","放弃这次荣和会进入立直振听，本局不能再荣和。"),
                    ("放弃本次荣和，振听期限未确认。","振听持续时间未知","放弃这次荣和会进入振听，持续时间尚未确认。振听期间不能荣和。")})
                {
                    Missed("过","过牌。"+source+defense,result+defense);
                    Missed("过",$"过荣后{duration}，振听限制荣和，不限制自摸。"+future,result+"振听不影响自摸。"+future);
                }
                Missed(action,pon+old+defense,pon+now+defense);
                Missed("过","过牌。未确认。","过牌。未确认。");
                Missed("过",pon+old,pon+old);
                Missed(action,"过牌。"+old,"过牌。"+old);
                Missed("过",defense+old,defense+old);
                Console.WriteLine("33 expired + previous: pass, pon, endgame, unknown, original notes PASS");
            }
            Busy(null);
            return;
        }
        gate.SetResult();
        await Until(()=>late ? joint.PreviousResult!=null : joint.Result!=null);
        Print(late?"late":"both");
        if(!late)
        {
            Check(Visible().StartsWith(Version("Codex 建议手切东，","本巡 Codex 建议手切东。")) && Visible().Contains("Akagi 建议摸切五万。"),"split copy");
            await Until(()=>snapshot.Turn?.Candidates!=null);
            Check(Model().Trial && Model().Focus?.Tile?.Code=="2m" && Model().Split,"same-turn update");
            Console.WriteLine(Model().ActionText+" / Trial="+Model().Trial);
            await Return();
            string summary=Version("Codex 建议手切东，Akagi 建议摸切五万。","本巡 Codex 建议手切东。Akagi 建议摸切五万。");
            Check(Visible()==summary && Model().Focus?.Facts?.UnseenUpper==86,"primary evidence");
            string recommendation=panel.Recommendation;
            await Select("5m");
            Check(Model().Focus?.Facts?.UnseenUpper==76 && Visible()==summary &&
                panel.Recommendation==recommendation,"five trial");
            Console.WriteLine(Model().ActionText+" / "+Model().Focus!.Count+" / "+Visible());
            await Return();
            await Select("2m");
            pane.Publish!(new());
            Check(!panel.HasTrial && comparison.DataContext==null,"trial on stop");
            Call(pane,"PublishTimed",snapshot,clock);
            Check(!panel.HasTrial,"trial restored after stop");
            await Select("2m");
            Check(brief.Children.Count>0,"same turn closed");
            await Push([rows[4]]);
            Print("discard");
        }
        Check(brief.Children.Count==0,"stale brief");
        Check(snapshot.Turn==null && joint.Requests==1 && probe.Count==1 && Visible().Split('\n')[1]==previous,"rotation");
        var saved=(PracticeGame)Call(session,"Snapshot")!;
        var frame=PracticeFrames.Review(saved,0);
        Console.WriteLine("review "+frame.Status+" / "+frame.Action+" / "+frame.Detail);
        var writer=Field<object>(session,"writer");
        await (Task)writer.GetType().GetMethod("Drain")!.Invoke(writer,null)!;
        writer.GetType().GetField("Failed")!.SetValue(writer,true);
        Paint();
        Check(Visible().StartsWith("当前对局的临时记录保存失败") && pane.Status.StartsWith("检查点写入失败"),"checkpoint warning");
        Busy(null);
        PracticeJournal.Save(root,new("hanchan",1,[saved.Plays[0],
            new(1,10,"5m",false,"5m",true),new(1,15,"1z",false,"5m",true),new(1,20,"2s",false,null,null)]));
        tabs.SelectedIndex=1;
        var filter=Field<ComboBox>(pane,"filter");
        var hands=Field<ComboBox>(pane,"hands");
        string Contents(TextBlock text)=>new TextRange(text.ContentStart,text.ContentEnd).Text;
        string Copy()=>string.Join(" ",Walk<TextBlock>(Field<StackPanel>(pane,"area"))
            .Where(x=>!brief.IsAncestorOf(x)).Select(Contents));
        Console.WriteLine(Copy());
        Check(Copy().Contains("你摸切五万") && !Copy().Contains("Codex"),"review");
        hands.SelectedIndex=1;
        filter.SelectedIndex=1;
        Check(Copy().Contains("出牌方式不同"),"same tile");
        Click(pane,FinalCopy?"下一条":"下一巡");
        if(FinalCopy) Check(pane.Status=="第1局 · 本局第3次舍牌 · 第2条分歧，共2条。","disagreement "+pane.Status);
        var before=Copy();
        Lookup(Walk<TextBlock>(pane).Single(t=>Contents(t).StartsWith("你手切东")),"手切");
        Layout();
        scroll.ScrollToVerticalOffset(45);
        Layout();
        var y=scroll.VerticalOffset;
        Click(pane,"查看完整词条");
        Layout();
        Check(Walk<TextBlock>(pane).Any(x=>x.Text=="手切"),"review link");
        Click(pane,"返回复盘");
        Layout();
        Console.WriteLine($"review return {y}->{scroll.VerticalOffset} {pane.Status} {Copy()}");
        Check(y>0 && y==scroll.VerticalOffset && filter.SelectedIndex==1 && hands.SelectedIndex==1 &&
            Field<int>(pane,"position")==1 && before==Copy(),"review state");
        Click(pane,"收起");
        filter.SelectedIndex=2;
        Check(Copy().Contains("无法比较"),"missing reference");
        Check(!app.Window.IsVisible,"visible");
    }
}
