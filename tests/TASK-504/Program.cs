using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MahjongCodex.App.UI;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using Move = MahjongCodex.Domain.Action;

static class Program
{
    static int checks;
    static void Check(bool ok,string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        checks++;
    }

    static IEnumerable<T> Walk<T>(DependencyObject obj) where T : UIElement
    {
        if (obj is UIElement { Visibility: not Visibility.Visible }) yield break;
        if (obj is T element) yield return element;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++)
            foreach(var child in Walk<T>(VisualTreeHelper.GetChild(obj,i))) yield return child;
    }

    sealed class Command(Action<object?> action) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add {} remove {} }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => action(parameter);
    }

    static DisplaySnapshot Fixture(bool pressure=false, bool next=false)
    {
        const string json = """
            {"match_format":"hanchan","round_wind":"E","round_number":1,"honba":0,"sticks":0,
             "self":0,"dealer":0,"scores":[25000,25000,25000,25000],"riichi":[false,false,false,false],
             "hand":["2m","4m","8m","3p","6p","8p","2s","4s","7s","1z","4z","5z","7z","5m"],
             "draw":"5m","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":["1p"]}
            """;
        var state = State.FromJson(pressure ? json.Replace("[false,false,false,false]","[false,true,true,false]")
            .Replace("\"discards\":[[],[],[],[]]","\"discards\":[[],[],[\"1z\"],[]]") :
            next ? json.Replace("5m","4p").Replace("\"discards\":[[],[],[],[]]",
                "\"discards\":[[\"5m\"],[\"9s\"],[\"9s\"],[\"9s\"]]") : json);
        var drawn = Move.FromJson("""{"id":"draw","kind":"discard","tile":"5m","tsumogiri":true}""".Replace("5m",state.Draw!.Code));
        var east = Move.FromJson("""{"id":"east","kind":"discard","tile":"1z","tsumogiri":false}""");
        var session = new TableSession(TableSourceKind.AkagiLog, 1);
        var legal = new LegalActions([drawn,east],true,[]);
        var limit = TimeSpan.FromSeconds(4);
        var table = new TableSnapshot(session,3,SyncStatus.Synchronized,true,state,
            decisionId:next ? "demo/1/4" : "demo/1/3",legal:legal,deadline:limit);
        var key = table.Key!;
        var bot = new Suggestion(key,drawn,AdviceSource.Akagi,TimeSpan.Zero,"Akagi 模型参考",ReferenceSource.BotReaction);
        var cloud = bot with{Action=east,Source=AdviceSource.Cloud,Reason="比较进张"};
        return new DisplaySnapshot { Session=session, Sync=SyncStatus.Synchronized, Live=true, Focused=true,
            Connected=true, TargetConfirmed=true, Position=state,
            Turn=new(key,limit,legal,true,cloud,cloud,bot,TurnEvidence.Immediate(table,default)) };
    }

    static void Layout(FrameworkElement view,int width)
    {
        view.Measure(new Size(width,double.PositiveInfinity));
        view.Arrange(new Rect(0,0,width,Math.Ceiling(view.DesiredSize.Height)));
        view.UpdateLayout();
    }

    [STAThread]
    static void Main(string[] args)
    {
        var split=Fixture();
        var pressure=Fixture(pressure:true);
        var t=split.Turn!;
        var (draw,east)=(t.Candidates!.Value[0],t.Candidates.Value[1]);
        var current=split;
        var commands=new DisplayCommands(
            SelectTrial:new Command(o=>current=current with{Trial=(TrialSelection)o!}),
            ResetTrial:new Command(_=>current=current with{Trial=null}));
        var ui=new ComparisonView(commands);
        var factoryCalls=0;
        ui.Resources["MahjongCodex.TermText"]=new Func<string,FrameworkElement>(s=>{
            factoryCalls++;
            return new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap};
        });
        ComparisonModel Read(DisplaySnapshot s)=>ComparisonModel.FromPublished(s,commands)!;
        ComparisonModel Rows(params CandidateEvidence[] rows)=>Read(split with{Turn=t with{Candidates=[..rows]}});
        var early=split with{Turn=t with{Candidates=null,Primary=t.Akagi,Codex=null}};
        ui.Present(early);
        Check(((ComparisonModel)ui.DataContext).Headline=="摸切五万","first reference");
        ui.Present(split);
        Layout(ui,1040);
        var model=(ComparisonModel)ui.DataContext;
        Console.WriteLine(model.Explanation+" / "+model.Comparison);
        Check(model.Explanation=="手切东和摸切五万都是五向听，但手切东的进张上限多10张。","22");
        Check(model.Comparison=="按整手牌计算，手切东有24种有效进张，最多86张。摸切五万有21种有效进张，最多76张。","23");
        var calls=factoryCalls;
        ui.Present(split with{Status="更新"});
        Check(calls==factoryCalls && calls>=3,"lookup body reuse");
        var diff=Rows(draw,east with{Shanten=4,UnseenUpper=35,Improvements=null});
        Check(diff.Explanation.Contains("更接近听牌") && !diff.Comparison.Contains("41张"),"24");
        var ready=Rows(draw with{Shanten=0},east with{Shanten=0});
        Check(ready.Explanation.Contains("都能听牌") && !ready.Explanation.Contains("都是听牌"),"25");
        var unknown=Move.FromJson("""{"id":"cut","kind":"discard","tile":"5m","tsumogiri":false}""");
        var pick=t.Primary! with{Action=unknown};
        var same=Read(split with{Turn=t with{Primary=pick,Codex=pick,Legal=new([unknown,draw.Action],true,[])}});
        Check(same.Comparison.Contains("出牌方式不同"),"26");
        var copy=typeof(ComparisonModel).Assembly.GetType("MahjongCodex.Desktop.Comparison.ComparisonCopy")!;
        var method=copy.GetMethod("SameTile",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!;
        Check(((string)method.Invoke(null,["五万",true,null])!).Contains("缺少手切或摸切信息"),"26 presentation fallback");
        Check(Rows().Explanation.Contains("现有数据不足") && Rows().Comparison=="","27");
        Check(!Rows(east).Explanation.Contains("10张") && Rows(east).Comparison.Contains("缺少摸切五万后的向听数"),"missing row");
        Check(Rows(east,east,draw).Focus!.Facts==null,"ambiguous");
        Check(Rows(east,draw with{UnseenUpper=null}).Comparison.Contains("缺少完整"),"missing upper");
        Check(Rows(new CandidateEvidence(east.Action,PointsRange:"5,200点")).Explanation.Contains("查看牌理"),"28");
        var trial=split with{Trial=new(t.Key,draw.Action)};
        Check(Read(trial with{Turn=t with{Candidates=[east]}}).Explanation.Contains("返回首选"),"29");
        Layout(ui,1040);
        var choice=Walk<Button>(ui).Single(b=>b.CommandParameter is TrialSelection s && s.Action==draw.Action);
        choice.Command!.Execute(choice.CommandParameter);
        ui.Present(current);
        Layout(ui,500);
        var prediction=Read(current);
        Console.WriteLine(prediction.Explanation);
        Check(prediction.Explanation=="如果改为摸切五万，手牌是五向听，未见的有效进张最多有76张。" &&
            prediction.Extra=="" && prediction.Comparison=="","trial");
        Walk<Button>(ui).Single(b=>Equals(b.Content,"返回首选")).Command!.Execute(null);
        Check(current.Trial==null && Read(current).Explanation==model.Explanation,"return");
        var danger=Read(pressure);
        Console.WriteLine(danger.Explanation+" / "+danger.Comparison+" / "+danger.Watch.Basis);
        Check(danger.Explanation.StartsWith("对家和下家都已立直。东是对家的现物，但系统估计打东向下家放铳的风险仍然较高。")
            && danger.Comparison.Contains("75张"),"two threats");
        Check(model.Watch.Safety=="如果打出东，系统估计你向对家放铳的风险为中等。","34");
        Check(model.Watch.Basis=="目前还不能确认东是对家的现物。算上你手里的牌，目前能看到1张东。" &&
            danger.Watch.Basis=="对家已经打过一张东。算上你手里的这张，一共能看到两张东。","35");
        var passed=east with{Risks=[new(Opponent.Across,"现物",true,"该家立直后同种牌已通过")]};
        Check(Read(pressure with{Turn=t with{Candidates=[passed]}}).Watch.Basis.Contains("对家当时没有荣和"),"36");
        var evidence=(ToggleButton)ui.FindName("Evidence");
        Check(Equals(evidence.Content,"查看风险依据 ＋"),"37 open");
        evidence.IsChecked=true;
        evidence.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Check(Equals(evidence.Content,"收起风险依据 −"),"37 close");
        var old=((ContentControl)ui.FindName("ExplanationBody")).Content;
        var next=Fixture(next:true);
        ui.Present(next);
        Console.WriteLine(Read(next).Explanation+" / "+Read(next).Comparison);
        Check(Read(next).Focus?.Facts is {Shanten:4,UnseenUpper:35} && old is FrameworkElement{Parent:null}
            && evidence.IsChecked==false,"new turn");
        Check(!Read(next with{Trial=trial.Trial}).Trial,"stale selection");
        ui.Present(next.At(t.Deadline));
        Check(ui.DataContext==null && ((ContentControl)ui.FindName("ExplanationBody")).Content==null,"expiry");
        var sample=Samples.Build();
        foreach(int width in new[]{820,819,821,500,360,275,790})
        {
            Layout(sample,width);
            Samples.Validate(sample,width,Check);
        }
        if(args.Contains("--window")) Samples.Show(sample,ui,split,pressure,Check);
        Console.WriteLine($"PASS {checks} checks, window={args.Contains("--window")}");
    }
}
