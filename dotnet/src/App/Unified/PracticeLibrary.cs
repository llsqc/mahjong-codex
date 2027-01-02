using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using MahjongCodex.Desktop.Theme;
using Entry=MahjongCodex.Practice.MahjongTerms.Entry;
using static MahjongCodex.Practice.MahjongTerms;

namespace MahjongCodex.Practice;

public sealed partial class PracticePane
{
    readonly Stack<(Entry Term,double Offset)> trail=new();
    Entry? article=ById.GetValueOrDefault("genbutsu");
    string query="";
    int group=-1;
    bool composing,narrow,showDetail,favoritesOnly;
    TextBox search=null!;
    ComboBox categories=null!;
    ListBox results=null!;
    TextBlock count=null!,notice=null!;
    Button favoriteFilter=null!;
    Grid book=null!;
    Border directory=null!;
    StackPanel detail=null!;
    readonly HashSet<string> favorites=new();
    bool loaded,broken;
    string FavoriteFile=>Path.Combine(home,"mahjong-favorites-v1.txt");

    void LoadFavorites()
    {
        if(!loaded)
        {
            loaded=true;
            try
            {
                var file=new FileInfo(FavoriteFile);
                if(file.LinkTarget!=null || file.Exists && file.Length>4096) throw new InvalidDataException();
                if(!file.Exists) return;
                var ids=File.ReadAllLines(file.FullName);
                if(ids.Any(id=>!ById.ContainsKey(id))) throw new InvalidDataException();
                favorites.UnionWith(ids);
            }
            catch(Exception e) when(Expected(e)) { broken=true; }
        }
        if(broken) Warn("无法读取原有收藏。仍可查词，本次更改仅在当前窗口保留。");
    }

    void Warn(string value)
    {
        notice.Text=value;
        notice.Visibility=value.Length>0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void Favorite(Entry term)
    {
        if(!favorites.Add(term.Id)) favorites.Remove(term.Id);
        if(!broken)
        {
            try
            {
                if(new FileInfo(FavoriteFile).LinkTarget!=null) throw new IOException();
                var temp=FavoriteFile+"."+Guid.NewGuid().ToString("N")+".tmp";
                using(var output=new StreamWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)))
                    foreach(string id in favorites.Order(StringComparer.Ordinal)) output.WriteLine(id);
                File.Move(temp,FavoriteFile,true);
                Warn("");
            }
            catch(Exception e) when(Expected(e))
            {
                Warn("收藏未能写入本机。本次更改暂时保留在当前窗口，请检查目录写入权限。");
            }
        }
        if(favoritesOnly && !favorites.Contains(term.Id)) RefreshResults(true);
        else
        {
            RefreshResults(false);
            RenderArticle(term,PageScroll()?.VerticalOffset??0);
        }
    }

    void BuildLibrary(Entry? requested)
    {
        composing=false;
        if(requested!=null)
        {
            article=requested;
            group=-1;
            favoritesOnly=false;
            query="";
        }
        showDetail=requested!=null;
        notice=Text("");
        Warn("");
        LoadFavorites();
        search=new TextBox{Text=query,MinHeight=38,VerticalContentAlignment=VerticalAlignment.Center,Padding=new(9,4,9,4)};
        AutomationProperties.SetName(search,"按词名、日文或罗马字搜索");
        categories=Choice(120);
        categories.Margin=new(0,7,0,7);
        categories.Items.Add("全部分类");
        foreach(string name in Categories) categories.Items.Add(name);
        categories.SelectedIndex=group+1;
        AutomationProperties.SetName(categories,"分类");
        favoriteFilter=Button("",()=>{favoritesOnly=!favoritesOnly; RefreshResults(true);});
        count=Text("","Caption");
        results=new ListBox{MaxHeight=390,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        ScrollViewer.SetHorizontalScrollBarVisibility(results,ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(results,"检索结果");
        // Keep automatic selection inside the list. Its inner ScrollViewer has already
        // revealed the row; only keyboard navigation should also pan the page.
        results.RequestBringIntoView+=(sender,e)=>
        {
            if(sender is ListBox {IsKeyboardFocusWithin:false}) e.Handled=true;
        };
        directory=Panel(Text("查找术语","Heading"),Text("输入中文、日文或罗马字","Caption"),
            search,categories,favoriteFilter,Button("清除条件",ClearQuery),count,results);
        directory.VerticalAlignment=VerticalAlignment.Top;
        detail=new StackPanel();
        book=new Grid();
        book.ColumnDefinitions.Add(new());
        book.ColumnDefinitions.Add(new());
        book.Children.Add(directory);
        book.Children.Add(detail);
        book.SizeChanged+=(_,_)=>FitBook(book.ActualWidth);
        var heading=new WrapPanel{Margin=new(0,20,0,10)};
        heading.Children.Add(Button(fromReview?"返回复盘":"返回对局助手",ReturnToSource));
        heading.Children.Add(Text("麻将知识库","Title"));
        heading.Children.Add(Text("四人日麻","Caption"));
        // Content is not attached yet. Focus once on entry, never on later resizes or queries.
        void FocusSearch(object sender,RoutedEventArgs e)
        {
            var box=(TextBox)sender;
            box.Loaded-=FocusSearch;
            if(reading && box==search && box.IsVisible && !IsKeyboardFocusWithin) box.Focus();
        }
        if(requested==null) search.Loaded+=FocusSearch;
        Content=Column(heading,notice,book);
        FitBook(ActualWidth>0 ? ActualWidth : 1000);
        TextCompositionManager.AddPreviewTextInputStartHandler(search,(_,_)=>composing=true);
        TextCompositionManager.AddPreviewTextInputUpdateHandler(search,(_,_)=>composing=true);
        search.AddHandler(TextCompositionManager.TextInputEvent,new TextCompositionEventHandler((_,_)=>
        {
            if(composing) { composing=false; QueryChanged(); }
        }),true);
        search.LostKeyboardFocus+=(_,_)=>{ if(composing) { composing=false; QueryChanged(); } };
        search.TextChanged+=(_,_)=>QueryChanged();
        categories.SelectionChanged+=(_,_)=>{group=categories.SelectedIndex-1; RefreshResults(true);};
        search.PreviewKeyDown+=(_,e)=>
        {
            if(composing || e.Key==Key.ImeProcessed) return;
            if(e.Key==Key.Enter) { OpenSelection(); e.Handled=true; }
            else if(e.Key==Key.Down && results.SelectedItem is ListBoxItem item)
            {
                item.Focus();
                e.Handled=true;
            }
        };
        results.PreviewKeyDown+=(_,e)=>{ if(e.Key==Key.Enter) { OpenSelection(); e.Handled=true; } };
        results.PreviewMouseLeftButtonUp+=(_,e)=>
        {
            if(e.OriginalSource is DependencyObject node &&
                ItemsControl.ContainerFromElement(results,node) is ListBoxItem row)
            {
                results.SelectedItem=row;
                OpenSelection();
                e.Handled=true;
            }
        };
        RefreshResults(false);
        if(article!=null && results.Items.Count>0) RenderArticle(article,0);
        PageScroll()?.ScrollToTop();
    }

    void FitBook(double width)
    {
        narrow=width<820;
        book.ColumnDefinitions[0].Width=narrow ? new GridLength(1,GridUnitType.Star) : new GridLength(280);
        book.ColumnDefinitions[1].Width=narrow ? new GridLength(0) : new GridLength(1,GridUnitType.Star);
        Grid.SetColumn(detail,narrow?0:1);
        detail.Margin=new(narrow?0:18,0,0,0);
        directory.Visibility=narrow && showDetail ? Visibility.Collapsed : Visibility.Visible;
        detail.Visibility=narrow && !showDetail ? Visibility.Collapsed : Visibility.Visible;
        if(detail.Children.Count>0) detail.Children[0].Visibility=narrow ? Visibility.Visible : Visibility.Collapsed;
    }

    void QueryChanged()
    {
        if(composing || query==search.Text) return;
        query=search.Text;
        RefreshResults(true);
    }

    void ClearQuery()
    {
        composing=false;
        favoritesOnly=false;
        search.Clear();
        categories.SelectedIndex=0;
        RefreshResults(true);
        search.Focus();
    }

    void RefreshResults(bool changed)
    {
        var matches=Search(query,group,favoritesOnly ? favorites : null);
        favoriteFilter.Content=favoritesOnly ? "浏览全部" : $"只看收藏  {favorites.Count}";
        results.Items.Clear();
        foreach(var term in matches)
        {
            var item=new ListBoxItem{Content=term.Name+(favorites.Contains(term.Id)?"    ★":""),
                Tag=term,Padding=new(10,7,8,7),FontSize=15};
            results.Items.Add(item);
            if(!changed && term==article) results.SelectedItem=item;
        }
        count.Text=matches.Length==0 ? favoritesOnly && favorites.Count==0 ?
            "还没有收藏。选择“浏览全部”查看词条。" : "没有找到匹配词条，请清除条件再试。" : $"共 {matches.Length} 条";
        if(results.SelectedIndex<0 && matches.Length>0) results.SelectedIndex=0;
        if(results.SelectedItem!=null) results.ScrollIntoView(results.SelectedItem);
        if(!changed) return;
        trail.Clear();
        showDetail=false;
        if(matches.Length>0) RenderArticle(matches[0],0);
        else detail.Children.Clear();
        FitBook(book.ActualWidth);
    }

    void OpenSelection()
    {
        if(results.SelectedItem is not ListBoxItem {Tag:Entry entry}) return;
        showDetail=true;
        trail.Clear();
        RenderArticle(entry,0);
        FitBook(book.ActualWidth);
        detail.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    void Back()
    {
        if(trail.TryPop(out var previous)) RenderArticle(previous.Term,previous.Offset);
        else if(narrow && showDetail) DirectoryView();
        else ReturnToSource();
    }

    void DirectoryView()
    {
        trail.Clear();
        showDetail=false;
        FitBook(book.ActualWidth);
        search.Focus();
        PageScroll()?.ScrollToTop();
    }

    void RenderArticle(Entry term,double offset)
    {
        article=term;
        detail.Children.Clear();
        detail.Children.Add(Button("返回目录",DirectoryView));
        detail.Children[0].Visibility=narrow ? Visibility.Visible : Visibility.Collapsed;
        if(trail.Count>0) detail.Children.Add(Button("返回上一词",Back));
        var favorite=Button(favorites.Contains(term.Id)?"取消收藏":"收藏词条",()=>Favorite(term));
        var heading=new DockPanel();
        DockPanel.SetDock(favorite,Dock.Right);
        heading.Children.Add(favorite);
        heading.Children.Add(Text(term.Name,"Title"));
        TextBlock Paragraph(string value)
        {
            var block=Text(value);
            block.FontSize=16;
            block.LineHeight=27;
            return block;
        }
        detail.Children.Add(Panel(Text(Categories[term.Group],"Caption"),heading,
            Text(string.Join(" · ",term.Aliases.Distinct().Where(a=>a!=term.Name)),"Caption"),Paragraph(term.Definition)));
        var faces=new StackPanel{Orientation=Orientation.Horizontal};
        var tiles=term.Tiles;
        for(int i=0;i<tiles.Length;i++)
            faces.Children.Add(new TileFace{Tile=new(tiles[i]),Margin=new(2,5,2,5),
                Mark=i==term.Key?TileMark.Primary:TileMark.None});
        string Name(string tile)=>MoveText(PracticeText.TileName(tile));
        var names=tiles.Select((t,i)=>i==term.Key?"【"+Name(t)+"】":Name(t));
        detail.Children.Add(Felt(Column(Light("牌例　【 】标出关键牌","Caption"),
            new Viewbox{Child=faces,Margin=new(0,20,0,0),HorizontalAlignment=HorizontalAlignment.Left,StretchDirection=StretchDirection.DownOnly},
            Light(string.Join(" ",names),"Caption"),Light(term.Example))));
        var links=new WrapPanel();
        foreach(string id in term.Links)
            if(ById.TryGetValue(id,out var related))
                links.Children.Add(Button("相关术语　"+related.Name,()=>
                {
                    trail.Push((term,PageScroll()?.VerticalOffset??0));
                    RenderArticle(related,0);
                }));
        var readingBody=Column(Text("实战用法","Heading"),Paragraph(term.Usage),
            Text("容易混淆","Heading"),Paragraph(term.Limit));
        if(term.Rule.Length>0) readingBody.Children.Add(Text("规则差异　"+term.Rule,"Caption"));
        readingBody.Children.Add(links);
        readingBody.Children.Add(Text("校对依据　四人日麻 · "+Basis[term.Group],"Caption"));
        detail.Children.Add(Panel(readingBody));
        PageScroll()?.ScrollToVerticalOffset(offset);
    }
}
