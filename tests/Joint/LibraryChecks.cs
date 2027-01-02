using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using MahjongCodex.App.Unified;
using MahjongCodex.Practice;

static partial class Midpoint
{
    static void Library(string root)
    {
        var app=new ClientPages(root);
        var pane=Field<PracticePane>(app,"practice");
        var factory=(Func<string,FrameworkElement>)app.Window.FindResource("MahjongCodex.TermText");
        const string source="立直振听、立直振听、振听、无筋、筋、双碰、碰牌、赤宝牌、宝牌、未见进张上限。";
        var body=Walk<TextBlock>(factory(source)).Single();
        string Words(TextBlock block)=>string.Join("|",block.Inlines.OfType<Hyperlink>()
            .Select(l=>new TextRange(l.ContentStart,l.ContentEnd).Text));
        Check(Words(body)=="立直振听|振听|无筋|筋|双碰|碰|赤宝牌|宝牌|未见进张上限","compound links "+Words(body));
        Check(new TextRange(body.ContentStart,body.ContentEnd).Text==source,"lost source");
        var plain=Walk<TextBlock>(factory("未知文本。")).Single();
        Check(Words(plain)=="" && new TextRange(plain.ContentStart,plain.ContentEnd).Text=="未知文本。","fallback");
        Lookup(body,"无筋");
        var brief=Field<StackPanel>(pane,"brief");
        Check(brief.Children.Count==1,"factory brief");
        Lookup(body,"振听");
        Check(brief.Children.Count==1 && Walk<TextBlock>(brief).Any(t=>t.Text=="振听"),"one brief");
        Press(Walk<Button>(brief).Single(b=>Equals(b.Content,"收起")));
        Check(brief.Children.Count==0,"close");
        Click(pane,"麻将知识库");
        ListBox Results()=>Field<ListBox>(pane,"results");
        TextBox Search()=>Field<TextBox>(pane,"search");
        StackPanel Detail()=>Field<StackPanel>(pane,"detail");
        bool Article(string name)=>Walk<TextBlock>(Detail()).Any(x=>x.Text==name);
        bool modern=Results().Items.Count==74;
        void LookupName(string input,string name)
        {
            Search().Text=input;
            if(modern) Call(pane,"OpenSelection");
            Check(Article(name),"lookup "+input);
        }
        var entries=Results().Items.Cast<ListBoxItem>().Select(x=>x.Tag!).ToArray();
        string Read(object x,string name)=>(string)x.GetType().GetProperty(name)!.GetValue(x)!;
        var ids=entries.Select(x=>Read(x,"Id")).ToHashSet();
        Check(entries.Length==(modern?74:49) && ids.Count==entries.Length,"distinct ids");
        var graph=entries.ToDictionary(x=>Read(x,"Id"),x=>Read(x,"Related").Split(' '));
        var seen=new HashSet<string>();
        void Visit(string id) { if(seen.Add(id)) foreach(string next in graph[id]) Visit(next); }
        Visit("genbutsu");
        Check(seen.Count==(modern?74:26) && graph.Values.Sum(x=>x.Distinct().Count())==(modern?204:100),"graph");
        foreach(var entry in entries)
        {
            var name=Read(entry,"Name");
            Check(Words(Walk<TextBlock>(factory(name)).Single())==name,"single term "+name);
            var links=Read(entry,"Related").Split(' ');
            Check(links.Length>0 && links.All(ids.Contains) && !links.Contains(Read(entry,"Id")),"related "+name);
            LookupName(name,name);
            LookupName(Read(entry,"Id"),name);
            foreach(string alias in Read(entry,"Names").Split('|')) LookupName(alias,name);
            if(modern)
            {
                Check(Walk<Button>(Detail()).Count(b=>b.Tag is string id && links.Contains(id))==links.Length,"link buttons "+name);
                Check(Read(entry,"Definition").Length>8 && Read(entry,"Example").Length>7 && Read(entry,"Source").Length>6,"body "+name);
                continue;
            }
            Check(Walk<Button>(Detail()).Count(b=>b.Content is string s && s.StartsWith("相关术语"))==links.Length,"link buttons");
            Check(Read(entry,"Definition").Length>8 && Read(entry,"Limit").Length>6 && Read(entry,"Example").Length>7 &&
                Read(entry,"Usage").Length>8,"body "+name);
        }
        Click(pane,"清除条件");
        var group=Field<ComboBox>(pane,"categories");
        int[] sizes=modern?[11,13,6,12,9,8,4,5,3,3]:[6,7,7,6,9,9,5];
        for(int i=0;i<sizes.Length;i++)
        {
            group.SelectedIndex=i+1;
            Check(Results().Items.Count==sizes[i],"category "+i);
        }
        Click(pane,"清除条件");
        if(modern)
        {
            LookupName("对子","对子");
            LookupName("トイツ","对子");
            LookupName("toitsu","对子");
            Search().Text="役种";
            Check(Results().Items.Count==4,"category keyword");
            LookupName("riichi","立直");
            Click(pane,"什么时候适合默听？");
            Click(pane,"不立直也能荣和吗？");
            Click(pane,"役牌");
            Click(pane,"返回「有役」");
            Click(pane,"返回「默听」");
            Click(pane,"返回「立直」");
            Check(Article("立直") && Search().Text=="riichi","reading trail");
            LookupName("现物","现物");
            Click(pane,"为什么四万对他安全？");
            Click(pane,"牌河");
            Click(pane,"可见牌");
            Click(pane,"返回「牌河」");
            Click(pane,"返回「舍牌振听」");
            Click(pane,"返回「现物」");
            Lookup(Walk<TextBlock>(Detail()).Single(x=>x.Text.StartsWith("某家打过")),"舍牌振听");
            Click(pane,"查看完整词条");
            Check(Article("舍牌振听"),"article inline");
            Click(pane,"返回「现物」");
            Check(Words(Walk<TextBlock>(factory(@"隔壁、符合、一番话。玩家名：立直。C:\牌河\现物.txt")).Single())=="","context");
        }
        LookupName("  GeN  butsu  ","现物");
        LookupName("現物","现物");
        LookupName("げんぶつ","现物");
        LookupName("立直振听","立直振听");
        var composition=new TextComposition(InputManager.Current,Search(),"现物");
        Search().RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice,composition)
            {RoutedEvent=TextCompositionManager.PreviewTextInputStartEvent});
        Search().Text="现";
        Check(Article("立直振听"),"IME changed early");
        Search().Text="现物";
        Search().RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice,composition)
            {RoutedEvent=TextCompositionManager.TextInputEvent,Handled=true});
        if(modern)
        {
            Check(Article("立直振听") && Results().Items.Count==1,"IME commit list only");
            Call(pane,"OpenSelection");
            Call(pane,"DirectoryView");
        }
        Check(Article("现物"),"IME commit");
        if(modern)
        {
            foreach(double w in new[]{819d,820d,821d})
            {
                Call(pane,"FitBook",w);
                Check((Detail().Visibility==Visibility.Visible)==(w>=820) && Article("现物") && Search().Text=="现物","breakpoint");
            }
        }
        Call(pane,"FitBook",720d);
        Check(Detail().Visibility==Visibility.Collapsed,"narrow directory");
        Call(pane,"OpenSelection");
        Check(Field<Border>(pane,"directory").Visibility==Visibility.Collapsed && Article("现物"),"narrow detail");
        Click(pane,modern?"没有现物时怎么看筋？":"相关术语　筋");
        Click(pane,modern?"两面":"相关术语　两面");
        Click(pane,modern?"返回「筋」":"返回上一词");
        Check(Article("筋"),"related history");
        Click(pane,modern?"返回「现物」":"返回上一词");
        Check(Article("现物"),"related origin");
        Click(pane,"返回目录");
        Check(Search().Text=="现物" && Results().Items.Count==1,"query history");
        Call(pane,"FitBook",1100d);
        Check(Field<Border>(pane,"directory").Visibility==Visibility.Visible && Detail().Visibility==Visibility.Visible,"two columns");
        Search().Text="not-a-word";
        void Empty()
        {
            Check(Results().Items.Count==0 && (modern?Article("现物") && Field<TextBlock>(pane,"outside").Visibility==Visibility.Visible:Detail().Children.Count==0),"stale article");
            Click(pane,"返回对局助手");
            Click(pane,"麻将知识库");
            Check(Results().Items.Count==0 && (modern?Article("现物") && Field<TextBlock>(pane,"outside").Visibility==Visibility.Visible:Detail().Children.Count==0),"stale on re-entry");
        }
        Empty();
        Click(pane,"清除条件");
        LookupName("genbutsu","现物");
        Click(pane,"收藏词条");
        string file=Path.Combine(root,"mahjong-favorites-v1.txt");
        Check(File.ReadAllLines(file) is ["genbutsu"],"persist only id");
        var second=Field<PracticePane>(new ClientPages(root),"practice");
        Click(second,"麻将知识库");
        Press(Field<Button>(second,"favoriteFilter"));
        Check(Field<ListBox>(second,"results").Items.Count==1,"favorites reload");
        Press(Field<Button>(pane,"favoriteFilter"));
        Click(pane,"取消收藏");
        Empty();
        Press(Field<Button>(pane,"favoriteFilter"));
        Check(Results().Items.Count>0,"leave empty favorites");
        foreach(bool malformed in new[]{false,true})
        {
            string other=Directory.CreateDirectory(Path.Combine(root,malformed?"corrupt":"blocked")).FullName;
            string path=Path.Combine(other,"mahjong-favorites-v1.txt");
            if(malformed) File.WriteAllText(path,"unknown"); else Directory.CreateDirectory(path);
            var unavailable=Field<PracticePane>(new ClientPages(other),"practice");
            Click(unavailable,"麻将知识库");
            Click(unavailable,"收藏词条");
            Check(Field<TextBlock>(unavailable,"notice").Visibility==Visibility.Visible,"storage warning");
            Click(unavailable,modern?"没有现物时怎么看筋？":"相关术语　筋");
            Check(Field<ListBox>(unavailable,"results").Items.Count==entries.Length,"storage blocked reading");
            if(malformed) Check(File.ReadAllText(path)=="unknown","overwrote corrupt file");
        }
        if(modern) KnowledgeBranches(root);
        Console.WriteLine(modern?"PASS 74 entries, 10 categories, 204 edges, all reachable, aliases, links, IME, narrow/back, empty re-entry, favorites and faults":"PASS 49 entries, 7 categories, aliases, links, IME, narrow/back, empty re-entry, favorites and faults");
    }
}
