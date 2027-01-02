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
        Check(!Act("保存设置",FinalCopy?"选择日志文件":"选文件").Contains("刷新") && !AkagiSetup.Load(home).Discover,"manual");
        // Invalid local path is rejected before any process check or launch.
        Walk<TextBox>(settings).First().Text="invalid";
        Act("保存设置","未能保存");
        Act(FinalCopy?"启动原版 Akagi":"启动完整 Akagi","未能启动");
        if(FinalCopy)
        {
            var method=typeof(PracticePane).GetMethod("LogConsent",BindingFlags.Static|BindingFlags.NonPublic)!;
            foreach(bool cloud in new[]{true,false})
            {
                string mode=cloud?"联合分析":"仅本地 Akagi";
                var consent=(string)method.Invoke(null,["hanchan","synthetic",mode,cloud])!;
                Check(new[]{mode,"synthetic","新追加的一场练习","在本机记录手牌、参考、时延与点数","不会代替你操作网页",
                    cloud?"手牌、公开局面、合法动作、本地计算结果和 Akagi 的建议发送给 Codex。每次有效决策最多请求一次，会消耗当前订阅额度。":
                    "不调用 Codex，也不消耗 Codex 订阅额度。"}.All(consent.Contains),"consent "+consent);
            }
        }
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
        bool scoped=typeof(PracticeReview).GetMethod("NoMatch",BindingFlags.Static|BindingFlags.NonPublic)?.GetParameters().Length==3;
        PracticeJournal.Save(home,new("hanchan",scoped?2:1,[new(1,1,"5m",true,"5m",true)]));
        ((TabControl)app.Window.FindName("Surface")).SelectedIndex=1;
        var filter=Field<ComboBox>(pane,"filter");
        var area=Field<StackPanel>(pane,"area");
        string Copy()=>string.Join(" ",Walk<TextBlock>(area).Select(x=>x.Text));
        string Info()=>Field<TextBlock>(pane,"info").Text;
        filter.SelectedIndex=1;
        Check(Copy().Contains(FinalCopy?"本场没有符合条件的舍牌":"本次筛选没有结果") && !Copy().Contains("无法读取"),"no match");
        Console.WriteLine(Copy());
        if(FinalCopy)
        {
            Field<ComboBox>(pane,"hands").SelectedIndex=1;
            Check(Copy().Contains("本局没有符合条件的舍牌"),"no match in selected hand");
        }
        if(scoped)
        {
            var hands=Field<ComboBox>(pane,"hands");
            Check(Equals(hands.Items[0],"全部局次") && Equals(filter.Items[0],"全部舍牌"),"filter names");
            void Expect(int hand,int choice,string body)
            {
                hands.SelectedIndex=hand;
                filter.SelectedIndex=choice;
                string hint=choice==2 ? " 仅检查实时记录。重建的舍牌无法确认当时的显示情况，仍可在全部舍牌中查看。" : "";
                Check(Copy()==filter.Items[choice]+" "+body+hint,"42 "+Copy());
                Console.WriteLine($"42 hand={hand} "+Copy());
            }
            void Restored()
            {
                Check(Field<int[]>(pane,"indices") is [0] && Copy().Contains("你摸切五万"),"42 recovery "+Copy());
            }
            foreach(int choice in new[]{1,2})
            {
                Expect(0,choice,"本场没有符合条件的舍牌。请切换到“全部舍牌”。");
                filter.SelectedIndex=0;
                Restored();
                Expect(1,choice,"本局没有符合条件的舍牌。请切换到“全部舍牌”。");
                filter.SelectedIndex=0;
                Restored();
                Expect(2,choice,"本局没有你的舍牌。请选择“全部局次”和“全部舍牌”。");
                hands.SelectedIndex=0;
                filter.SelectedIndex=0;
                Restored();
            }
            Expect(2,0,"本局没有你的舍牌。请选择“全部局次”。");
            hands.SelectedIndex=0;
            Restored();
        }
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
        Check(Info().Contains(FinalCopy?"本巡由日志重建，无法确认建议当时的首次显示时间。":"根据日志重建") && !Copy().Contains("首次显示时间"),"rebuilt evidence");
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
        Check(all.Contains("日志重建 · 普通") && all.Contains(FinalCopy?"无法确认建议当时的首次显示时间。":"无法确认当时的显示时间"),"rebuilt timing");
        Check(!Report(game with {LivePlays=0},true).Contains("· 舍牌 "),"all rebuilt");
        Console.WriteLine("40 both 1,3,4,5 / 6; 249 included, 250 excluded, all-rebuilt issues 0");
        if(FinalCopy)
        {
            Check(Info().Contains("缺少局末点数 · 本局第1次舍牌 · 第1条提示异常，共4条。"),"issue position "+Info());
            Check(issue.Contains("重建部分无法确认当时的显示时间") && all.Contains("全场共舍牌6次，其中1次没有同巡参考，0次与参考不同。") &&
                all.Contains("5/6") && all.Contains("2/5次") && all.Contains("1次在首次显示后不足250毫秒") &&
                all.Contains("第95百分位为751毫秒") && all.Contains("记录到首次显示时间3次"),"statistics "+all);
            var rebuilt=Report(game with {LivePlays=0},false);
            Check(rebuilt.Contains("没有实时舍牌记录") && !rebuilt.Contains("未记录首次显示时间") &&
                !rebuilt.Contains("记录到首次显示时间0次") && !rebuilt.Contains("百分位"),"rebuilt denominator");
            var misses=Report(game with {
                Plays=[new(1,1,"5m",true,null,null),new(1,2,"5m",true,null,null)],
                Rounds=[new("E",1,0,[25000,25000,25000,25000],[26000,24000,25000,25000],"win")],
                LivePlays=null,LiveOperations=null,
                Details=[Detail(null,false,null) with {MissReason="repeated_early"},Detail(null,false,null) with {MissReason="no_window"}]
            },false);
            Check(misses.Contains("同牌重复时建议提前到达 1") && misses.Contains("未将它用于这一巡") &&
                misses.Contains("未能确定这一巡的决策时点") && misses.Contains("没有可用的首次显示时间记录") &&
                misses.Contains($"{25000:N0} → {26000:N0}") && !misses.Contains("百分位"),"misses "+misses);
            var id=Guid.NewGuid();
            PracticeJournal.SaveCheckpoint(home,id,new("hanchan",1,[new(1,1,"5m",true,null,null)]));
            var recovery=(Border)Call(app,"Recovery")!;
            var record=Walk<TextBox>(recovery).Single(x=>x.IsReadOnly).Text;
            Check(record.Contains("未完成的练习记录 · "+id.ToString("N")[..8]) && !record.Contains("#0"),"checkpoint "+record);
            Console.WriteLine("consent both; filters; checkpoint short id; rebuilt, no sample, P95, 249/250; miss reasons PASS");
        }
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
