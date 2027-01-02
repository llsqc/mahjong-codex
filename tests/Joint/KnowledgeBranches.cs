using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using MahjongCodex.App.Unified;
using MahjongCodex.App.Demo;
using MahjongCodex.Practice;
using MahjongCodex.Replay;

static partial class Midpoint
{
    static void KnowledgeBranches(string root)
    {
        var home=Directory.CreateDirectory(Path.Combine(root,"branches")).FullName;
        var app=new ClientPages(home);
        var settings=(Border)Call(app,"Paths")!;
        string Act(string name,string expected)
        {
            Press(Walk<Button>(settings).Single(b=>Equals(b.Content,name)));
            var label=Walk<TextBlock>(settings).Last().Text;
            Check(label.Contains(expected) && !label.Contains("导出"),name+" "+label);
            Console.WriteLine(name+" "+label);
            return label;
        }
        var discovery=Walk<CheckBox>(settings).Single();
        discovery.IsChecked=true;
        Act("保存设置","刷新");
        Check(AkagiSetup.Load(home).Discover,"saved discovery");
        discovery.IsChecked=false;
        Check(!Act("保存设置","选文件").Contains("刷新") && !AkagiSetup.Load(home).Discover,"manual");
        // Invalid local path is rejected before any process check or launch.
        Walk<TextBox>(settings).First().Text="invalid";
        Act("保存设置","未能保存");
        Act("启动完整 Akagi","未能启动");
        var journal=new JournalCommands(home,new Dictionary<string,DemoMatch>());
        using var output=new StringWriter();
        var existing=Path.Combine(home,"match-1.mcj");
        File.WriteAllText(existing,"sentinel");
        try { journal.Execute(output,"export","1"); throw new Exception("export accepted absent match"); }
        catch(InvalidDataException)
        {
            Check(output.ToString().Contains("导出失败") && File.ReadAllText(existing)=="sentinel","export");
            Console.Write(output);
        }

        var pane=Field<PracticePane>(app,"practice");
        PracticeJournal.Save(home,new("hanchan",1,[new(1,1,"5m",true,"5m",true)]));
        ((TabControl)app.Window.FindName("Surface")).SelectedIndex=1;
        var filter=Field<ComboBox>(pane,"filter");
        var area=Field<StackPanel>(pane,"area");
        string Copy()=>string.Join(" ",Walk<TextBlock>(area).Select(x=>x.Text));
        string Info()=>Field<TextBlock>(pane,"info").Text;
        filter.SelectedIndex=1;
        Check(Copy().Contains("本次筛选没有结果") && !Copy().Contains("无法读取"),"no match");
        Console.WriteLine(Copy());
        Call(pane,"LoadGame",999L);
        Check(Copy().Contains("无法读取") && !Copy().Contains("筛选"),"unreadable");
        Console.WriteLine(Copy());
        void Game(PracticeGame game)
        {
            typeof(PracticePane).GetField("game",Hidden)!.SetValue(pane,game);
            var hands=Field<ComboBox>(pane,"hands");
            if(hands.Items.Count==0) hands.Items.Add("全部局次");
            hands.SelectedIndex=0;
            filter.SelectedIndex=0;
            Call(pane,"Rebuild");
        }
        Game(new("hanchan",1,[]));
        Check(Copy().Contains("没有本人舍牌") && !Copy().Contains("筛选"),"empty");
        Console.WriteLine(Copy());
        PracticeDetail Detail(int? display,bool expired=false,int? match=0)=>new("normal",match,expired,display,expired?5000:1000,[],null,[]);
        var game=new PracticeGame("hanchan",1,Enumerable.Range(1,6)
            .Select(i=>new PracticeDiscard(1,i,"5m",true,i==3?null:"5m",i==3?null:true)).ToArray())
        {
            Details=[Detail(751),Detail(750),Detail(null,false,null),Detail(null),Detail(0,true),Detail(null)],
            Rounds=[new("E",1,0,[25000,25000,25000,25000],null,"unknown")],
            LivePlays=5,LiveOperations=0
        };
        Game(game);
        Check(Field<int[]>(pane,"indices").Length==6,"all turns");
        Call(pane,"Step",5);
        Check(Info().Contains("根据日志重建") && !Copy().Contains("首次显示时间"),"rebuilt evidence");
        filter.SelectedIndex=2;
        Check(Field<int[]>(pane,"indices") is [0,2,3,4] && Info().Contains("仅检查实时"),"issue turns");
        string Report(PracticeGame item,bool issues)
        {
            using var text=new StringWriter();
            PracticeReview.Write(1,item,false,text,issues);
            return text.ToString();
        }
        var issue=Report(game,true);
        var all=Report(game,false);
        foreach(int i in Enumerable.Range(1,6))
            Check(issue.Contains("· 舍牌 "+i+" ")==(i is 1 or 3 or 4 or 5) && all.Contains("· 舍牌 "+i+" "),"issue details "+i);
        Check(all.Contains("日志重建 · 普通") && all.Contains("无法确认当时的显示时间"),"rebuilt timing");
        Check(!Report(game with {LivePlays=0},true).Contains("· 舍牌 "),"all rebuilt");
        Console.WriteLine("40 both 1,3,4,5 / 6; 249 included, 250 excluded, all-rebuilt issues 0");
        var describe=typeof(ClientPages).GetMethod("OperationText",BindingFlags.Static|BindingFlags.NonPublic)!;
        string Show(string scope,string outcome,string? suggested=null,string? actual=null,int? match=null,int? display=null)
        {
            var op=scope=="result" ? new PracticeOperation(1,12,12,"ryukyoku",-1,null,scope,[],null,null,outcome,null,null,400) :
                new PracticeOperation(1,12,13,"dahai",1,"5m",scope,scope=="forced"?["pass"]:["pass","pon:5m:1:5m5m"],suggested,actual,outcome,match,display,400);
            string text=(string)describe.Invoke(null,[op])!;
            Console.WriteLine(text);
            Check(!text.Contains(scope) && !text.Contains(outcome),"raw code");
            return text;
        }
        var unknown=Show("choice","unknown");
        Check(unknown.Contains("可选操作") && unknown.Contains("无法确认") && !unknown.Contains("过牌") && !unknown.Contains("毫秒"),"unknown");
        Check(Show("forced","observed",null,"pass").Contains("被动操作。未记录建议，实际过牌"),"forced");
        Check(Show("choice","observed","pon:5m:1:5m5m","pass",0,0).Contains("匹配耗时0毫秒，首次显示时间0毫秒"),"zero");
        Check(Show("uncertain","interrupted").Contains("中断"),"interrupted");
        Check(Show("recovery","unclaimed").Contains("未观察到响应"),"no response");
        Check(Show("result","exhaustive").Contains("荒牌流局"),"draw");
        Check(Show("choice","observed","pass","pon:5m:1:5m5m",123).Contains("匹配耗时123毫秒，首次显示时间未记录"),"missing display");
    }
}
