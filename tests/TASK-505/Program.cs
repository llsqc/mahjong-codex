using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using Move = MahjongCodex.Domain.Action;

static class Program
{
    static int count;
    static void Check(bool ok, string tag)
    {
        if (!ok) throw new InvalidOperationException(tag);
        count++;
    }

    static readonly Move Pon=Move.FromJson("""{"id":"pon","kind":"pon","tile":"2p","target":3,"consumed":["2p","2p"]}""");
    static readonly Move Chi=Move.FromJson("""{"id":"chi","kind":"chi","tile":"2p","target":3,"consumed":["3p","4p"]}""");
    static readonly Move Pass=Move.FromJson("""{"id":"pass","kind":"pass"}""");
    static readonly Move Ron=Move.FromJson("""{"id":"ron","kind":"ron","target":3,"tile":"2p"}""");
    static readonly Move Ready=Move.FromJson("""{"id":"ready","kind":"riichi","tile":"9s","tsumogiri":false}""");
    static readonly Move Cut=Move.FromJson("""{"id":"cut","kind":"discard","tile":"9s","tsumogiri":false}""");

    static State Hand(bool response=false,bool open=false,bool? locked=false,int?[]? scores=null)
    {
        string[] hand=response
            ? ["2p","2p","3p","4p","5p","6p","7p","8p","2m","3m","4m","5s","5s"]
            : ["1m","2m","3m","4m","5m","6m","7p","8p","9p","1z","1z","9s","3p","4p"];
        if(open) hand=hand.Where(t=>t is not ("6p" or "7p" or "8p")).ToArray();
        object[] melds=open ? [new {kind="pon",tile="6s",target=1,consumed=new[]{"6s","6s"}}] : [];
        return State.FromJson(JsonSerializer.Serialize(new{
            match_format="hanchan", round_wind="E", round_number=1, honba=0, sticks=0, self=0, dealer=0,
            scores=scores??[25000,27000,24000,24000],riichi=new bool?[]{locked,false,false,false},
            hand,draw=response ? null : "4p",
            discards=new string[][]{[],[],[],response?["2p"]:[]},
            melds=new object[][]{melds,[],[],[]}, dora_indicators=new[]{"1p"}
        }));
    }

    static DisplaySnapshot Turn(State state, Move first, Move other, params Move[] more)
    {
        var legal=new LegalActions([first,other,..more],true,[]);
        foreach(var action in legal.Actions) state.ValidateAction(action);
        var session=new TableSession(TableSourceKind.AkagiLog,1);
        var key=new DecisionKey(session,"synthetic");
        var primary=new Suggestion(key,first,AdviceSource.Cloud,TimeSpan.Zero,"参考",ReferenceSource.BotReaction);
        var bot=primary with{Source=AdviceSource.Akagi,Action=other};
        var turn=new DisplayTurn(key,TimeSpan.FromSeconds(4),legal,!legal.Actions.Contains(Pass),primary,primary,bot,
            first==Cut || first==Ready ? [new(Cut,0,8),new(Ready,0,8)] : null);
        return new DisplaySnapshot{Session=session,Live=true,Sync=SyncStatus.Synchronized,TargetConfirmed=true,
            Connected=true,Focused=true,Position=state,Turn=turn};
    }

    static ComparisonModel Model(string name,DisplaySnapshot data)
    {
        var model=ComparisonModel.FromPublished(data,new())!;
        Console.WriteLine($"{name} {model.Headline} / {model.Explanation} / {model.Comparison} / {model.Extra}");
        return model;
    }

    [STAThread]
    static void Main(string[] args)
    {
        var declare=Turn(Hand(),Ready,Cut);
        var normal=Model("30",declare);
        Check(normal.Explanation.EndsWith("未见的待牌最多有8张。立直后通常要摸切，不能再随意调整手牌。"),"30");
        Check(normal.Comparison=="如果想保留调整手牌的余地，可以选择默听。","31");
        var silent=Turn(Hand(),Cut,Ready);
        var note="手切9s可选立直或默听。选择默听，保留换牌空间，未确认和牌役。";
        var caveat=Model("31-yaku",silent with{Turn=silent.Turn! with{Primary=silent.Turn.Primary! with{Reason=note}}});
        Check(caveat.Extra=="目前尚未确认是否有役。" && caveat.Comparison.Contains("通常要摸切"),"31 yaku");
        foreach(var locked in new bool?[]{true,null})
            Check(!Model("31-locked",Turn(Hand(locked:locked),Cut,Ready)).Explanation.Contains("默听"),"state");
        Check(!Model("31-missing",silent with{Turn=silent.Turn! with{Candidates=null}}).Explanation.Contains("默听"),"shanten");
        Check(!Model("31-solo",silent with{Turn=silent.Turn! with{Legal=new([Cut],true,[])}}).Explanation.Contains("默听"),"no declaration");
        var closed=Turn(Hand(true),Pon,Pass);
        var call=Model("32",closed);
        Check(call.Explanation=="碰二筒可以凑成一副刻子，但会失去门前状态。","pon");
        Check(call.Comparison=="如果这次不碰，就能保留门前状态。","pass");
        var opened=Model("32-open",Turn(Hand(true,true),Pass,Pon));
        Check(!opened.Explanation.Contains("门前") && !opened.Comparison.Contains("门前"),"already open");
        var multiple=Model("32-many",Turn(Hand(true),Pass,Chi,Pon));
        Check(multiple.Explanation.Contains("吃、碰") && multiple.Explanation.Contains("门前"),"multi");
        var skip=Turn(Hand(true),Pass,Ron,Pon);
        var missed=Model("33",skip);
        Check(missed.Explanation=="如果这次放弃荣和，在你下次摸牌前就不能再荣和。这段状态称为临时振听。","temporary");
        Check(!missed.Explanation.Contains("不碰") && missed.Comparison=="如果选择荣和，本局就此结束。","ron priority");
        var lockedPass=Model("33-locked",Turn(Hand(true,locked:true),Pass,Ron));
        Check(lockedPass.Explanation.Contains("立直振听，本局不能再荣和") && !lockedPass.Explanation.Contains("临时"),"riichi");
        var unknown=Model("33-unknown",Turn(Hand(true,locked:null),Pass,Ron));
        Check(unknown.Explanation.Contains("无法判断振听会持续多久") && !unknown.Explanation.Contains("临时"),"unknown");
        var ponRon=Model("33-pon",Turn(Hand(true),Pon,Ron,Pass));
        Check(ponRon.Explanation.StartsWith("如果这次放弃荣和") && ponRon.Explanation.Contains("一副刻子"),"same tile");
        var panel=new PanelModel(new(),new());
        void Score(string expected,params int?[] scores)
        {
            panel.Present(declare with{Position=Hand(scores:scores)});
            Console.WriteLine("38/39 "+panel.Placement);
            Check(panel.Placement==expected,expected);
        }
        Score("同分，顺位待定",25000,25000,28000,22000);
        Score("顺位未知",25000,null,28000,22000);
        Score("暂列第1",33000,26000,22000,19000);
        Score("暂列第2，距上一名还差2,000点",25000,27000,24000,24000);
        Score("暂列第3，距上一名还差1,000点",25000,32000,26000,17000);
        Score("暂列第3，距上一档分数还差2,000点",25000,27000,27000,21000);
        Score("暂列第4，距上一名还差13,000点",-1000,12000,32000,57000);
        if(args.Contains("--window")) Show(declare,closed,skip);
        Console.WriteLine($"PASS {count} checks window={args.Contains("--window")}");
    }

    static IEnumerable<TextBlock> Lines(DependencyObject target)
    {
        if(target is UIElement {IsVisible:false}) yield break;
        if(target is TextBlock block) yield return block;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(target);i++)
            foreach(var item in Lines(VisualTreeHelper.GetChild(target,i))) yield return item;
    }

    static void Show(DisplaySnapshot declare,DisplaySnapshot closed,DisplaySnapshot skip)
    {
        using var gate=new Mutex(false,@"Local\MahjongCodex.CheckJoint.WindowFocus");
        try { if(!gate.WaitOne(TimeSpan.FromMinutes(2))) throw new TimeoutException("window"); }
        catch(AbandonedMutexException) { }
        try
        {
            var ui=new ComparisonView(new());
            var win=new MainPanelWindow(new(ui),new(),true){ShowActivated=false};
            var client=(FrameworkElement)win.Content;
            void Save(string name,DisplaySnapshot snapshot,int width,int height,double zoom=1)
            {
                win.Width=width;
                win.Height=height;
                client.LayoutTransform=new ScaleTransform(zoom,zoom);
                ui.Present(snapshot);
                win.Present(snapshot);
                ((ToggleButton)ui.FindName("Versus")).IsChecked=true;
                if(!win.IsVisible) win.Show();
                win.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                win.UpdateLayout();
                var model=(ComparisonModel)ui.DataContext;
                var placement=((PanelModel)win.DataContext).Placement;
                var lines=Lines(client).ToArray();
                var title=lines.Single(t=>t.Text==model.Title);
                var score=lines.Single(t=>t.Text==placement);
                Check(title.ActualHeight<40 && score.ActualWidth>0 && score.ActualHeight<30,"title and placement");
                Check(lines.Any(t=>t.Text==model.Explanation),"explanation");
                var dpi=VisualTreeHelper.GetDpi(client);
                var size=client.LayoutTransform.TransformBounds(new Rect(client.RenderSize));
                var bmp=new RenderTargetBitmap((int)Math.Ceiling(size.Width*dpi.DpiScaleX),
                    (int)Math.Ceiling(size.Height*dpi.DpiScaleY),dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);
                var bg=new DrawingVisual();
                using(var drawing=bg.RenderOpen()) drawing.DrawRectangle(win.Background,null,size);
                bmp.Render(bg);
                bmp.Render(client);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bmp));
                using var file=File.Create("scratch/copy/"+name+".png");
                encoder.Save(file);
                Console.WriteLine($"{name} {width}x{height} DIP scale={dpi.DpiScaleX:P0} layout={zoom:P0} {placement}");
            }
            try
            {
                Save("ready",declare,1440,900);
                Save("call",closed,1120,760);
                Save("ron",skip,760,720);
                Save("narrow",declare with{Position=Hand(scores:[25000,27000,27000,21000])},580,740,1.25);
            }
            finally { win.Close(); }
        }
        finally { gate.ReleaseMutex(); }
    }
}
