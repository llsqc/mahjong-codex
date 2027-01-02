#if !BASELINE
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Presentation;
using Move = MahjongCodex.Domain.Action;

static class DeliveryChecks
{
    sealed class Command(Action<object?> action) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add {} remove {} }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => action(parameter);
    }

    static IEnumerable<T> Find<T>(DependencyObject root) where T : FrameworkElement
    {
        if (root is T item && item.IsVisible) yield return item;
        for (var i=0; i<VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Find<T>(VisualTreeHelper.GetChild(root,i))) yield return child;
    }

    internal static void Run(DisplaySnapshot split, DisplaySnapshot pressure, string folder, bool show)
    {
        int count=0;
        void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            count++;
        }
        var turn=split.Turn!;
        var first=turn.Akagi!.Action;
        var east=turn.Primary!.Action;
        var pon=Move.FromJson("""{"id":"pon","kind":"pon","tile":"2p","consumed":["2p","2p"],"target":1}""");
        var pass=Move.FromJson("""{"id":"pass","kind":"pass"}""");
        var ron=Move.FromJson("""{"id":"ron","kind":"ron","tile":"2p","target":1}""");
        var ready=Move.FromJson("""{"id":"reach","kind":"riichi","tile":"1z","tsumogiri":false}""");
        DisplaySnapshot Pair(Move primary, Move other, string reason="参考")
        {
            var pick=turn.Primary with{Action=primary,Reason=reason};
            return split with{Turn=turn with{Legal=new([primary,other],true,[]),Primary=pick,Codex=pick,
                Akagi=turn.Akagi with{Action=other},Candidates=null,ChoiceReason=null}};
        }
        ComparisonModel Read(DisplaySnapshot value) => ComparisonModel.FromPublished(value,new())!;
        var call=Pair(pon,pass,"用2p、2p碰座位1的2p，失去门前状态。") with
        {
            Position=MahjongCodex.Domain.State.FromJson("""
                {"match_format":"hanchan","round_wind":"E","round_number":1,"honba":0,"sticks":0,
                 "self":0,"dealer":0,"scores":[25000,25000,25000,25000],"riichi":[false,false,false,false],
                 "hand":["2m","4m","8m","2p","2p","8p","2s","4s","7s","1z","4z","5z","7z"],
                 "draw":null,"discards":[[],["2p"],[],[]],"melds":[[],[],[],[]],"dora_indicators":["1p"]}
                """)
        };
        var model=Read(call);
        Console.WriteLine($"pon {model.Headline} | {model.Explanation} | {model.Comparison} | {model.Extra}");
        Check(model.Explanation.Contains("失去门前") && model.Comparison.Contains("保留门前") &&
            !model.ShowRiver && !model.HasExtra,"pon/pass");
        Check(Read(Pair(pass,ron)).Explanation.Contains("临时振听"),"pass ron");
        var reach=Pair(ready,east,"手切1z可选立直或默听。选择立直，之后换牌受限。自舍5m命中待牌，当前振听不能荣和。");
        var riichi=Read(reach with{Turn=reach.Turn! with{Candidates=[new(ready,0,4),new(east,0,4)]}});
        Check(riichi.Explanation.Contains("立直") && riichi.Comparison.Contains("默听"),"reach choice");
        Check(riichi.Explanation.Contains("五万") && riichi.Explanation.Contains("振听") &&
            !riichi.Extra.Contains("1z"),"furiten and Chinese tile names");
        var four=split with{Turn=turn with{Legal=new([first,east,
            Move.FromJson("""{"id":"west","kind":"discard","tile":"4z","tsumogiri":false}"""),
            Move.FromJson("""{"id":"white","kind":"discard","tile":"5z","tsumogiri":false}""")],true,[])}};
        Check(Read(four).Candidates(true).Count()==4 && Read(four).Candidates(false).Count()==3,"all options");
        var current=split;
        var commands=new DisplayCommands(SelectTrial:new Command(o=>current=current with{Trial=(TrialSelection)o!}),
            ResetTrial:new Command(_=>current=current with{Trial=null}));
        var ui=new ComparisonView(commands);
        var fallback=new PanelModel(new(),commands);
        fallback.Present(split);
        Check(fallback.ShowActions,"actions without comparison");
        var points=split with{Turn=turn with{Candidates=[new(east,PointsRange:"8,000点")]}};
        fallback.Present(points);
        Check(fallback.Points.Contains("8,000"),"primary points");
        fallback.Present(points with{Trial=new(turn.Key,first)});
        Check(fallback.ShowActions && !fallback.Points.Contains("8,000"),"no borrowed points");
        ContentControl Body(string name) => (ContentControl)ui.FindName(name+"Body");
        ui.Present(split);
        Check(Body("Explanation").Content is TextBlock { TextWrapping: TextWrapping.Wrap },"plain text");
        const string resource="MahjongCodex.TermText";
        ui.Resources[resource]=new Func<string,FrameworkElement>(_=>throw new InvalidOperationException());
        ui.Present(split);
        Check(Body("Explanation").Content is TextBlock plain && plain.Text==Read(split).Explanation,"factory failure");
        ui=new ComparisonView(commands);
        ui.Present(split);
        var calls=new List<string>();
        Func<string,FrameworkElement> factory=text=>{
            calls.Add(text);
            return new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Tag="reader"};
        };
        if (!show)
        {
            ui.Resources[resource]=factory;
            ui.Present(split);
        }
        MainPanelWindow? window=null;
        void Layout()
        {
            window?.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
            window?.UpdateLayout();
        }
        void Publish(DisplaySnapshot value)
        {
            current=value;
            ui.Present(value);
            window?.Present(value);
            Layout();
        }
        if (show)
        {
            window=new(new(ui),commands,true){ShowActivated=false};
            window.Resources[resource]=factory;
            window.Present(split);
            window.Show();
            Layout();
            Check(ui.IsLoaded && window.DataContext is PanelModel {ShowActions:false,ShowProcess:false},"mounted only once");
        }
        Check(Body("Explanation").Content is TextBlock{Tag:"reader"} && calls.Contains(Read(split).Comparison),"factory discovered");
        var body=Body("Explanation").Content;
        var oldCount=calls.Count;
        Publish(split with{Status="同步"});
        Check(calls.Count==oldCount && ReferenceEquals(body,Body("Explanation").Content),"reader reused");
        Publish(pressure);
        Check(calls.Contains(Read(pressure).Watch.Basis) && Read(pressure).Watch.Basis.Length>0,"risk basis");
        Publish(split);
        body=Body("Explanation").Content;
        var key=turn.Key with{DecisionId="demo/1/4"};
        Publish(split with{Turn=turn with{Key=key,Primary=turn.Primary with{Key=key},
            Codex=turn.Codex! with{Key=key},Akagi=turn.Akagi with{Key=key}}});
        Check(!ReferenceEquals(body,Body("Explanation").Content) && body is FrameworkElement{Parent:null},"replace reader on turn");
        Publish(split.Revoke());
        Check(Body("Explanation").Content==null && Body("Difference").Content==null && Body("Basis").Content==null,"revoke");
        if (window!=null)
        {
            void Toggle(string name)
            {
                var button=(ToggleButton)ui.FindName(name);
                button.IsChecked=true;
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Layout();
            }
            void Save(string name,int width,int height)
            {
                window.Width=width;
                window.Height=height;
                Layout();
                var client=(FrameworkElement)window.Content;
                var dpi=VisualTreeHelper.GetDpi(client);
                var bitmap=new RenderTargetBitmap((int)Math.Ceiling(client.ActualWidth*dpi.DpiScaleX),
                    (int)Math.Ceiling(client.ActualHeight*dpi.DpiScaleY),dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);
                var backdrop=new DrawingVisual();
                using (var brush=backdrop.RenderOpen())
                    brush.DrawRectangle(window.Background,null,new Rect(client.RenderSize));
                bitmap.Render(backdrop);
                bitmap.Render(client);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file=File.Create(Path.Combine(folder,name+".png"));
                encoder.Save(file);
                Console.WriteLine($"{name}: {width}x{height} DIP, {dpi.DpiScaleX:P0}, client {bitmap.PixelWidth}x{bitmap.PixelHeight}");
            }
            Publish(four);
            Toggle("Versus");
            Save("wide",1440,900);
            Toggle("AllRows");
            var buttons=Find<Button>(ui).Where(b=>b.CommandParameter is TrialSelection).ToList();
            Check(buttons.Count==4,"all buttons");
            var trial=buttons.Single(b=>b.CommandParameter is TrialSelection t && t.Action==first);
            trial.Command!.Execute(trial.CommandParameter);
            Publish(current);
            Check(current.Trial?.Action==first && !Find<TextBlock>(ui).Any(t=>t.Text.Contains("86张")),"trial command");
            Save("compact",1120,760);
            var reset=Find<Button>(ui).Single(b=>Equals(b.Content,"返回首选"));
            reset.Command!.Execute(null);
            Publish(current);
            Check(current.Trial==null && Read(current).Headline=="手切东","return command");
            Publish(pressure);
            Toggle("Across");
            Toggle("Evidence");
            Check(Body("Basis").Content is TextBlock river && river.Text.Contains("对家此前"),"seat switch");
            var longText=string.Concat(Enumerable.Repeat("长文换行检查。",28));
            Publish(Pair(east,first,longText));
            Save("narrow",800,720);
            Check(Body("Explanation").Content is TextBlock text && text.Text==longText && text.ActualHeight>45,"wrap");
            Publish(call);
            Save("call",1120,760);
            window.Close();
        }
        Console.WriteLine($"PASS {count} delivery checks, window={show}");
    }
}
#endif
