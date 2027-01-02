using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.App.UI;
using MoveAction = MahjongCodex.Domain.Action;

class Program
{
    static IEnumerable<TextBlock> Lines(DependencyObject root)
    {
        if (root is UIElement { Visibility: not Visibility.Visible }) yield break;
        if (root is TextBlock text) yield return text;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var line in Lines(VisualTreeHelper.GetChild(root, i))) yield return line;
    }

    [STAThread]
    static void Main(string[] args)
    {
        var first = MoveAction.FromJson("""{"id":"draw","kind":"discard","tile":"5m","tsumogiri":true}""");
        var east = MoveAction.FromJson("""{"id":"east","kind":"discard","tile":"1z","tsumogiri":false}""");
        const string stateJson = """
            {"match_format":"hanchan","round_wind":"E","round_number":1,"honba":0,"sticks":0,
             "self":0,"dealer":0,"scores":[25000,25000,25000,25000],"riichi":[false,false,false,false],
             "hand":["2m","4m","8m","3p","6p","8p","2s","4s","7s","1z","4z","5z","7z","5m"],
             "draw":"5m","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":["1p"]}
            """;
        var position = State.FromJson(stateJson);
        var session = new TableSession(TableSourceKind.AkagiLog, 1);
        var legal = new LegalActions([first, east], true, []);
        var limit = TimeSpan.FromSeconds(4);
        var table = new TableSnapshot(session, 3, SyncStatus.Synchronized, true, position,
            decisionId:"demo/1/3", legal:legal, deadline:limit);
        var key = table.Key!;
        var bot = new Suggestion(key, first, AdviceSource.Akagi, TimeSpan.Zero, "Akagi 模型参考", ReferenceSource.BotReaction);
        var initial = new DisplayTurn(key, limit, legal, true, bot, null, bot);
        var frame = new DisplaySnapshot { Session=session, Sync=SyncStatus.Synchronized, Live=true, Focused=true,
            Connected=true, TargetConfirmed=true, Position=position, Turn=initial };
        var ui = new ComparisonView(new());
        var folder = "scratch/compare/full";
        Directory.CreateDirectory(folder);
        string Capture(string name, DisplaySnapshot snapshot, int width=1040)
        {
            ui.Present(snapshot);
            foreach (var id in new[]{"Reason","Versus","Evidence"})
                ((ToggleButton)ui.FindName(id)).IsChecked=true;
            ui.Measure(new Size(width,double.PositiveInfinity));
            ui.Arrange(new Rect(0,0,width,ui.DesiredSize.Height));
            ui.UpdateLayout();
            var bitmap = new RenderTargetBitmap(width,(int)Math.Ceiling(ui.ActualHeight),96,96,PixelFormats.Pbgra32);
            bitmap.Render(ui);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(folder,name+".png"));
            encoder.Save(file);
            var text = string.Join(" | ", Lines(ui).Select(t=>t.Text).Where(t=>t.Length>0));
            Console.WriteLine($"{name} {text}");
            return text;
        }
        var early=Capture("first",frame);
        var firstModel = (ComparisonModel)ui.DataContext;
        var rows=TurnEvidence.Immediate(table, default);
        var cloud=new Suggestion(key,east,AdviceSource.Cloud,TimeSpan.Zero,"舍牌后向听数为5，改善牌中未见86张（含他家暗手等）。",ReferenceSource.BotReaction);
        var turn=initial with {Primary=cloud,Codex=cloud,Candidates=rows,ChoiceReason=cloud.Reason};
        var split=frame with{Turn=turn};
        var comparison=Capture("split",split);
        var trial=Capture("trial",split with{Trial=new(key,first)});
        var trialModel = (ComparisonModel)ui.DataContext;
        var same=Capture("same",split with{Turn=turn with{Akagi=bot with{Action=east}}});
        var missing=Capture("missing",split with{Turn=turn with{Candidates=null,ChoiceReason=null,Primary=cloud with{Reason="比较进张"}}});
        Console.WriteLine(string.Join(" ", rows.Select(r=>$"{r.Action.Id}={r.Shanten}/{r.UnseenUpper}")));
#if !BASELINE
        int count=0;
        void Check(bool ok,string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            count++;
        }
        ComparisonModel Model(DisplaySnapshot s) => ComparisonModel.FromPublished(s, new())!;
        Check(firstModel.Focus?.Selection.Action == first && firstModel.Focus.Facts == null,"immediate action");
        Check(early.Contains("摸切五万") && !early.Contains("模型参考") && !early.Contains("Codex"),"source only");
        Check(rows[0].UnseenUpper==76 && rows[1].UnseenUpper==86,"same Joint fixture");
        Check(comparison.Contains("两种打法都是五向听。手切东的进张上限比摸切五万多10张。"),"verified difference");
        Check(!comparison.Contains("模型参考") && comparison.Split("86张").Length==2,"no duplicate reason");
        Check(trial.Contains("本巡首选仍为手切东。") && trial.Contains("最多还有76张有效进张。"),"trial focus");
        Check(!trial.Contains("86张") && !trial.Contains("多10张") && trialModel.ChoiceReason==null &&
            trialModel.Codex==null && trialModel.Akagi==null,"trial details");
        Check(!same.Contains("vs") && same.Contains("一致") && !same.Contains("多10张"),"agreement");
        Check(missing.Split("没有足够的信息").Length==2 && !missing.Contains("86张"),"missing evidence");
        Check(Model(split with{Turn=turn with{Candidates=[rows[0],rows[1],rows[1]]}}).Focus!.Facts==null,"ambiguous");
        Check(Model(split with{Turn=turn with{Akagi=bot with{Key=new(session,"demo/1/2")}}}).Comparison=="","stale source");
        Check(!Model(split with{Trial=new(new(session,"demo/1/2"),first)}).Trial,"stale trial");
        Check(ComparisonModel.Create(split,limit,new())==null,"deadline");
        ui.Present(split.At(limit));
        Check(ui.DataContext==null && ui.Visibility==Visibility.Collapsed,"expiry");
        var fresh = frame with{Turn=initial with{Key=new(session,"demo/1/4")}};
        var next = Capture("next",fresh,740);
        Check(!next.Contains("86") && !next.Contains("76") && !next.Contains("摸切五万后"),"new turn");
        var danger = State.FromJson(stateJson.Replace("[false,false,false,false]","[false,true,true,false]")
            .Replace("\"discards\":[[],[],[],[]]","\"discards\":[[],[],[\"1z\"],[]]"));
        var defense = TurnEvidence.Immediate(new TableSnapshot(session,3,SyncStatus.Synchronized,true,danger,
            decisionId:"demo/1/3",legal:legal,deadline:limit),default);
        var pressure=split with{Position=danger,Turn=turn with{Candidates=defense,Primary=cloud with{Reason="比较进张"}}};
        var alert=Capture("risk",pressure,740);
        Check(alert.Contains("对家已立直，东是对家的现物。") && alert.Contains("下家已立直，系统估计"),"two threats");
        Check(alert.Contains("对家此前打出过与东同种的牌。"),"river");
        var pass=rows[1] with{Risks=[new(Opponent.Across,"现物",true,"该家立直后同种牌已通过")]};
        Check(Model(pressure with{Turn=turn with{Candidates=[pass]}}).Seats[1].Basis.Contains("未被对家荣和"),"passed");
        var unknown=rows[1] with{Risks=[new(Opponent.Across,null,null,"未确认现物")]};
        Check(Model(split with{Turn=turn with{Candidates=[unknown]}}).Seats[1].Safety.Contains("无法判断"),"unknown risk");
        var partial=rows[0] with{UnseenUpper=null};
        Check(!Model(split with{Turn=turn with{Candidates=[partial,rows[1]]}}).Comparison.Contains("多10张"),"missing upper");
        var hand=MoveAction.FromJson("""{"id":"hand","kind":"discard","tile":"5m","tsumogiri":false}""");
        var other=cloud with{Action=hand};
        var duplicate=turn with{Legal=new([first,hand],true,[]),Primary=other,Codex=other,Candidates=null};
        Check(Model(split with{Turn=duplicate}).Comparison.Contains("出牌方式不同"),"hand vs drawn");
        var red=MoveAction.FromJson("""{"id":"red","kind":"discard","tile":"0m","tsumogiri":false}""");
        Check(Model(split with{Turn=duplicate with{Legal=new([first,red],true,[]),Primary=other with{Action=red}}}).Headline=="手切赤五万","red five");
        Console.WriteLine($"PASS {count} checks, synthetic display only");
        DeliveryChecks.Run(split,pressure,folder,args.Contains("--window"));
#endif
    }
}
