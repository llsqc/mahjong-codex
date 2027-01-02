using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Documents;
using System.Windows.Media;
using Entry=MahjongCodex.Practice.MahjongTerms.Entry;
using static MahjongCodex.Practice.MahjongTerms;

namespace MahjongCodex.Practice;

public sealed partial class PracticePane
{
    record Visit(Entry Term,double Offset,double ListOffset,string Trigger,bool Rules,bool Names);
    readonly Stack<Visit> trail=new();
    readonly Dictionary<string,IInputElement> triggers=new();
    Expander? rules,aliases;
    Button toDirectory=null!;
    TextBlock outside=null!;
    string? warning;
    double articleOffset,directoryOffset;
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
        if(broken) Warn("无法读取原有收藏，你仍可正常查词。这个窗口里的收藏更改只保留到窗口关闭。");
    }

    void Warn(string value)
    {
        warning=value;
        notice.Text=value;
        notice.Visibility=value.Length>0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void Favorite(Entry term)
    {
        var offset=ListScroll()?.VerticalOffset??0;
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
                Warn("这次收藏更改尚未保存到本机。关闭窗口后可能丢失，请检查收藏目录的写入权限。");
            }
        }
        RefreshResults(false);
        ListScroll()?.ScrollToVerticalOffset(offset);
        favoriteAction.Content=favorites.Contains(term.Id)?"取消收藏":"收藏词条";
    }

    Button favoriteAction=null!;

    void BuildLibrary(Entry? requested)
    {
        composing=false;
        articleOffset=directoryOffset=0;
        if(requested!=null)
        {
            article=requested;
            group=-1;
            favoritesOnly=false;
            query="";
        }
        showDetail=requested!=null;
        notice=Text("");
        Warn(warning??"");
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
        // Pixel offsets let a partly visible row move just enough without changing the page.
        ScrollViewer.SetCanContentScroll(results,false);
        results.Loaded+=(_,_)=>RevealResult();
        results.IsVisibleChanged+=(_,e)=>{ if(e.NewValue is true) RevealResult(); };
        AutomationProperties.SetName(results,"检索结果");
        // Keep automatic selection inside the list. Its inner ScrollViewer has already
        // revealed the row; only keyboard navigation should also pan the page.
        results.RequestBringIntoView+=(sender,e)=>
        {
            if(sender is ListBox {IsKeyboardFocusWithin:false}) e.Handled=true;
        };
        directory=Panel(Text("查找术语","Heading"),Text("可输入中文名、日文名、别名或罗马字","Caption"),
            search,categories,favoriteFilter,Button("清除条件",ClearQuery),count,results);
        directory.VerticalAlignment=VerticalAlignment.Top;
        outside=Text("","Caption");
        detail=new StackPanel();
        book=new Grid();
        book.ColumnDefinitions.Add(new());
        book.ColumnDefinitions.Add(new());
        book.Children.Add(directory);
        book.Children.Add(detail);
        book.SizeChanged+=(_,e)=>
        {
            FitBook(book.ActualWidth);
            if(e.WidthChanged) RevealResult();
        };
        void Resize(object sender,SizeChangedEventArgs e)
        {
            if(e.HeightChanged) RevealResult();
        }
        var viewport=PageScroll();
        if(viewport!=null)
        {
            book.Loaded+=(_,_)=>viewport.SizeChanged+=Resize;
            book.Unloaded+=(_,_)=>viewport.SizeChanged-=Resize;
        }
        var heading=new WrapPanel{Margin=new(0,20,0,10)};
        heading.Children.Add(Button(fromReview?"返回复盘":"返回对局助手",ReturnToSource));
        toDirectory=Button("返回目录",DirectoryView);
        heading.Children.Add(toDirectory);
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
        if(article!=null) RenderArticle(article,0);
        PageScroll()?.ScrollToTop();
    }

    void FitBook(double width)
    {
        bool wasArticle=detail.Visibility==Visibility.Visible;
        narrow=width<820;
        book.ColumnDefinitions[0].Width=narrow ? new GridLength(1,GridUnitType.Star) : new GridLength(280);
        book.ColumnDefinitions[1].Width=narrow ? new GridLength(0) : new GridLength(1,GridUnitType.Star);
        Grid.SetColumn(detail,narrow?0:1);
        detail.Margin=new(narrow?0:18,0,0,0);
        directory.Visibility=narrow && showDetail ? Visibility.Collapsed : Visibility.Visible;
        detail.Visibility=narrow && !showDetail ? Visibility.Collapsed : Visibility.Visible;
        toDirectory.Visibility=narrow && showDetail ? Visibility.Visible : Visibility.Collapsed;
        if(wasArticle && !showDetail && narrow)
        {
            articleOffset=PageScroll()?.VerticalOffset??0;
            PageScroll()?.ScrollToVerticalOffset(directoryOffset);
        }
        else if(!wasArticle && !narrow)
        {
            directoryOffset=PageScroll()?.VerticalOffset??0;
            PageScroll()?.ScrollToVerticalOffset(articleOffset);
        }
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
        favoriteFilter.Content=favoritesOnly ? "退出收藏筛选" : $"只看收藏  {favorites.Count}";
        results.Items.Clear();
        int last=-1;
        foreach(var term in matches)
        {
            var label=Text(term.Name+(favorites.Contains(term.Id)?"    ★":""));
            label.FontSize=15;
            label.Margin=new(0);
            var lines=Column(label);
            if(last!=term.Group)
            {
                last=term.Group;
                var header=Text($"{Categories[last]} · {matches.Count(x=>x.Group==last)}","Caption");
                lines.Children.Insert(0,header);
            }
            var item=new ListBoxItem{Content=lines,Tag=term,Padding=new(9,7,6,7),BorderThickness=new(3,0,0,0)};
            AutomationProperties.SetName(item,term.Name);
            results.Items.Add(item);
            if((!changed || string.IsNullOrWhiteSpace(query)) && term==article) results.SelectedItem=item;
        }
        count.Text=matches.Length==0 ? favoritesOnly && favorites.Count==0 ?
            "你还没有收藏词条。选择“清除条件”可查看全部词条。" : "当前条件下没有匹配的词条。可以换个关键词，或选择“清除条件”重新查找。" : $"共 {matches.Length} 条";
        if(results.SelectedIndex<0 && matches.Length>0) results.SelectedIndex=0;
        MarkArticle();
        RevealResult();
    }

    bool revealPending;

    // The list is nested inside the page scroll viewer. A row visible to the
    // former can be below the latter. Restrict the list to the space below its
    // controls at page origin, then move only its own scroll position.
    void RevealResult()
    {
        if(revealPending || !reading) return;
        revealPending=true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>
        {
            revealPending=false;
            if(!reading || !results.IsVisible || PageScroll() is not {} page || !page.IsAncestorOf(results)) return;
            page.UpdateLayout();
            var transform=results.TransformToAncestor(page);
            double top=transform.Transform(new Point()).Y;
            double scale=transform.Transform(new Point(0,1)).Y-top;
            if(scale<=0) return;
            double limit=(page.ViewportHeight-top-page.VerticalOffset)/scale;
            results.MaxHeight=Math.Clamp(Math.Floor(limit)-12,80,390);
            page.UpdateLayout();
            if(results.SelectedItem is not ListBoxItem row || ListScroll() is not {} list ||
                !list.IsAncestorOf(row)) return;
            double y=row.TranslatePoint(new Point(),list).Y;
            double bottom=y+row.ActualHeight;
            if(y<0) list.ScrollToVerticalOffset(list.VerticalOffset+Math.Floor(y));
            else if(bottom>list.ViewportHeight)
                list.ScrollToVerticalOffset(list.VerticalOffset+Math.Ceiling(bottom-list.ViewportHeight));
        });
    }

    void MarkArticle()
    {
        bool found=false;
        foreach(ListBoxItem item in results.Items)
        {
            bool active=ReferenceEquals(item.Tag,article);
            found|=active;
            item.BorderBrush=active ? Ink("#116347") : Brushes.Transparent;
            item.Background=active ? Ink("#E3F2E9") : Brushes.Transparent;
            ((TextBlock)((StackPanel)item.Content).Children[^1]).FontWeight=active?FontWeights.Bold:FontWeights.Normal;
        }
        outside.Text=found || article==null ? "" : $"正在阅读的「{article.Name}」不在当前筛选结果中。";
        outside.Visibility=outside.Text.Length>0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void OpenSelection()
    {
        if(results.SelectedItem is not ListBoxItem {Tag:Entry entry}) return;
        if(narrow && !showDetail) directoryOffset=PageScroll()?.VerticalOffset??0;
        articleOffset=0;
        showDetail=true;
        trail.Clear();
        RenderArticle(entry,0);
        FitBook(book.ActualWidth>0?book.ActualWidth:narrow?720:1000);
        favoriteAction.Focus();
        PageScroll()?.ScrollToTop();
    }

    ScrollViewer? ListScroll()=>results.Template?.FindName("PART_ScrollViewer",results) as ScrollViewer
        ?? (VisualTreeHelper.GetChildrenCount(results)>0 && VisualTreeHelper.GetChild(results,0) is Border b
            ? b.Child as ScrollViewer : null);

    void Follow(Entry target,IInputElement trigger)
    {
        if(article==null || target==article) return;
        string key=triggers.FirstOrDefault(kv=>kv.Value==trigger).Key??"";
        trail.Push(new(article,PageScroll()?.VerticalOffset??0,ListScroll()?.VerticalOffset??0,
            key,rules?.IsExpanded==true,aliases?.IsExpanded==true));
        RenderArticle(target,0);
        if(triggers.TryGetValue("back",out var back)) back.Focus();
        PageScroll()?.ScrollToTop();
    }

    void Back()
    {
        if(trail.TryPop(out var previous))
        {
            RenderArticle(previous.Term,previous.Offset);
            if(rules!=null) rules.IsExpanded=previous.Rules;
            if(aliases!=null) aliases.IsExpanded=previous.Names;
            if(triggers.TryGetValue(previous.Trigger,out var trigger)) trigger.Focus();
            ListScroll()?.ScrollToVerticalOffset(previous.ListOffset);
            PageScroll()?.ScrollToVerticalOffset(previous.Offset);
        }
        else if(narrow && showDetail) DirectoryView();
        else ReturnToSource();
    }

    void DirectoryView()
    {
        CloseBrief();
        trail.Clear();
        showDetail=false;
        if(triggers.ContainsKey("back") && article!=null) RenderArticle(article,0);
        FitBook(book.ActualWidth>0?book.ActualWidth:720);
        search.Focus();
        PageScroll()?.ScrollToVerticalOffset(directoryOffset);
        RevealResult();
    }

    void RenderArticle(Entry term,double offset)
    {
        CloseBrief();
        article=term;
        if(results.Items.Cast<ListBoxItem>().FirstOrDefault(i=>ReferenceEquals(i.Tag,term)) is {} match)
            results.SelectedItem=match;
        RevealResult();
        triggers.Clear();
        rules=aliases=null;
        outside=Text("","Caption");
        MarkArticle();
        detail.Children.Clear();
        if(trail.TryPeek(out var prior))
        {
            var back=Button($"返回「{prior.Term.Name}」",Back);
            triggers.Add("back",back);
            detail.Children.Add(back);
        }
        var heading=new DockPanel();
        favoriteAction=Button(favorites.Contains(term.Id)?"取消收藏":"收藏词条",()=>Favorite(term));
        DockPanel.SetDock(favoriteAction,Dock.Right);
        heading.Children.Add(favoriteAction);
        var title=Text(term.Name,"Title");
        title.FontSize=28;
        heading.Children.Add(title);
        int section=0;
        StackPanel Paragraph(string value)
        {
            var block=Text("");
            block.FontSize=16;
            block.LineHeight=27;
            var host=new QuantityPanel{Children={block}};
            LinkWords(block,value,host,true,term);
            foreach(var link in block.Inlines.OfType<Hyperlink>())
                triggers.Add($"text{section}:"+((Entry)link.Tag).Id,link);
            section++;
            return host;
        }
        var intro=Column(outside,Text(Categories[term.Group],"Caption"),heading);
        var names=term.Aliases;
        if(names.Length>0) intro.Children.Add(Text(string.Join(" · ",names.Take(3)),"Caption"));
        if(names.Length>3)
        {
            aliases=new Expander{Header="更多名称",Content=Text(string.Join(" · ",names.Skip(3)),"Caption")};
            intro.Children.Add(aliases);
        }
        intro.Children.Add(Paragraph(term.Definition));
        detail.Children.Add(Panel(intro));
        if(term.Diagram is {} diagram)
        {
            detail.Children.Add(Text(diagram.Title,"Heading"));
            detail.Children.Add(ExampleGroups(diagram));
            if(diagram.Caption.Length>0) detail.Children.Add(Paragraph(diagram.Caption));
        }
        if(term.Points is {} table)
        {
            detail.Children.Add(Text(table.Title,"Heading"));
            detail.Children.Add(ExampleTable(table));
        }
        var links=new WrapPanel();
        var questions=term.Questions??[];
        foreach(string id in questions.Select(q=>q.Target).Where(term.Links.Contains).Concat(term.Links).Distinct())
        {
            if(id==term.Id || !ById.TryGetValue(id,out var related)) continue;
            var label=questions.FirstOrDefault(q=>q.Target==id)?.Prompt??related.Name;
            var button=Button(label,()=>{});
            button.Tag=id;
            button.Click+=(_,_)=>Follow(related,button);
            links.Children.Add(button);
            triggers.Add("related:"+id,button);
        }
        var body=new StackPanel();
        if(term.Topic.Length>0) body.Children.Add(Text(term.Topic,"Heading"));
        body.Children.Add(Paragraph(term.Example));
        body.Children.Add(links);
        rules=new Expander{Header="规则补充与出处",Margin=new(0,10,0,0),
            Content=Text((term.Rule.Length>0 ? term.Rule+"\n" : "")+term.Source,"Caption")};
        body.Children.Add(rules);
        detail.Children.Add(Panel(body));
        PageScroll()?.ScrollToVerticalOffset(offset);
    }
}
