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
        void LookupName(string input,string name)
        {
            Search().Text=input;
            Check(Article(name),"lookup "+input);
        }
        var entries=Results().Items.Cast<ListBoxItem>().Select(x=>x.Tag!).ToArray();
        string Read(object x,string name)=>(string)x.GetType().GetProperty(name)!.GetValue(x)!;
        var ids=entries.Select(x=>Read(x,"Id")).ToHashSet();
        Check(entries.Length==49 && ids.Count==49,"49 distinct ids");
        foreach(var entry in entries)
        {
            var name=Read(entry,"Name");
            Check(Words(Walk<TextBlock>(factory(name)).Single())==name,"single term "+name);
            var links=Read(entry,"Related").Split(' ');
            Check(links.Length>0 && links.All(ids.Contains) && !links.Contains(Read(entry,"Id")),"related "+name);
            LookupName(name,name);
            LookupName(Read(entry,"Id"),name);
            foreach(string alias in Read(entry,"Names").Split('|')) LookupName(alias,name);
            Check(Walk<Button>(Detail()).Count(b=>b.Content is string s && s.StartsWith("相关术语"))==links.Length,"link buttons");
            Check(Read(entry,"Definition").Length>8 && Read(entry,"Limit").Length>6 && Read(entry,"Example").Length>7 &&
                Read(entry,"Usage").Length>8,"body "+name);
        }
        Click(pane,"清除条件");
        var group=Field<ComboBox>(pane,"categories");
        int[] sizes=[6,7,7,6,9,9,5];
        for(int i=0;i<sizes.Length;i++)
        {
            group.SelectedIndex=i+1;
            Check(Results().Items.Count==sizes[i],"category "+i);
        }
        Click(pane,"清除条件");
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
        Check(Article("现物"),"IME commit");
        Call(pane,"FitBook",720d);
        Check(Detail().Visibility==Visibility.Collapsed,"narrow directory");
        Call(pane,"OpenSelection");
        Check(Field<Border>(pane,"directory").Visibility==Visibility.Collapsed && Article("现物"),"narrow detail");
        Click(pane,"相关术语　筋");
        Click(pane,"相关术语　两面");
        Click(pane,"返回上一词");
        Check(Article("筋"),"related history");
        Click(pane,"返回上一词");
        Check(Article("现物"),"related origin");
        Click(pane,"返回目录");
        Check(Search().Text=="现物" && Results().Items.Count==1,"query history");
        Call(pane,"FitBook",1100d);
        Check(Field<Border>(pane,"directory").Visibility==Visibility.Visible && Detail().Visibility==Visibility.Visible,"two columns");
        Search().Text="not-a-word";
        void Empty()
        {
            Check(Results().Items.Count==0 && Detail().Children.Count==0,"stale article");
            Click(pane,"返回对局助手");
            Click(pane,"麻将知识库");
            Check(Results().Items.Count==0 && Detail().Children.Count==0,"stale on re-entry");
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
            Click(unavailable,"相关术语　筋");
            Check(Field<ListBox>(unavailable,"results").Items.Count==49,"storage blocked reading");
            if(malformed) Check(File.ReadAllText(path)=="unknown","overwrote corrupt file");
        }
        Console.WriteLine("PASS 49 entries, 7 categories, aliases, links, IME, narrow/back, empty re-entry, favorites and faults");
    }
}
