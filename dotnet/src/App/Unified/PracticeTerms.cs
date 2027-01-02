using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Entry=MahjongCodex.Practice.MahjongTerms.Entry;
using static MahjongCodex.Practice.MahjongTerms;

namespace MahjongCodex.Practice;

public sealed partial class PracticePane
{
    readonly StackPanel brief=new(),bookBrief=new();
    StackPanel CurrentBrief=>reading ? bookBrief : brief;
    Hyperlink? anchor,sourceAnchor;
    ContentControl? briefSlot;
    IInputElement? origin;
    double originOffset;
    MahjongCodex.Domain.DecisionKey? termTurn;
    bool reading,fromReview;
    static readonly (string Word,Entry Term)[] vocabulary=ById.Values.SelectMany(t=>
        t.Name switch
        {
            "赤宝牌"=>new[]{t.Name,"赤五"},
            "向听数"=>new[]{t.Name,"向听"},
            "副露"=>new[]{t.Name,"鸣牌"},
            "未见进张上限"=>new[]{t.Name,"进张上限"},
            _=>new[]{t.Name}
        },(term,word)=>(Word:word,Term:term)).OrderByDescending(x=>x.Word.Length).ToArray();

    ScrollViewer? PageScroll()
    {
        var tabs=(TabControl)owner.FindName("Surface");
        return tabs.Template?.FindName("Scroll",tabs) as ScrollViewer;
    }

    void CloseBrief(bool focus=false)
    {
        briefSlot=null;
        CurrentBrief.Children.Clear();
        if(CurrentBrief.Parent is StackPanel parent) parent.Children.Remove(CurrentBrief);
        if(focus) anchor?.Focus();
        anchor=null;
    }

    void ResetReading()
    {
        CloseBrief();
        reading=false;
        anchor=sourceAnchor;
        sourceAnchor=null;
        CloseBrief();
        termTurn=null;
        trail.Clear();
        origin=null;
        Content=desk;
    }

    void TermKey(KeyEventArgs e)
    {
        if(e.Key!=Key.Escape) return;
        if(reading)
        {
            if(composing || categories.IsDropDownOpen) return;
            if(anchor!=null) { CloseBrief(true); e.Handled=true; return; }
            Back();
        }
        else if(anchor!=null) CloseBrief(true);
        else return;
        e.Handled=true;
    }

    Button LibraryButton(bool review)
    {
        var button=Button("麻将知识库",()=>{});
        button.Click+=(_,_)=>OpenLibrary(button,null,review);
        return button;
    }

    void ToggleBrief(StackPanel host,Hyperlink link,Entry term,bool review)
    {
        bool toggle=anchor==link;
        CloseBrief();
        if(toggle) return;
        anchor=link;
        briefSlot=host.Parent as ContentControl;
        var actions=new WrapPanel();
        actions.Children.Add(Button("收起",()=>CloseBrief(true)));
        if((reading || review) && !Busy) actions.Children.Add(Button("查看完整词条",()=>
        {
            if(reading) Follow(term,link);
            else OpenLibrary(link,term,true);
        }));
        CurrentBrief.Children.Add(Panel(Text(term.Name,"Heading"),Text(term.Definition),actions));
        host.Children.Add(CurrentBrief);
    }

    // Use a text flow rather than a row of buttons so words wrap with the source sentence.
    internal FrameworkElement TermText(string value)
    {
        var host=new QuantityPanel();
        var body=new TextBlock{TextWrapping=TextWrapping.Wrap};
        host.Children.Add(body);
        LinkWords(body,value,host,false);
        // ComparisonView replaces the text host as a whole when evidence changes.
        // Recover an open definition only in the same slot and decision.
        host.Unloaded+=(_,_) =>
        {
            if(reading || brief.Parent!=host || anchor?.Tag is not Entry current) return;
            var slot=briefSlot;
            var turn=termTurn;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>
            {
                if(reading || host.IsLoaded || brief.Parent!=host || !ReferenceEquals(anchor?.Tag,current)) return;
                CloseBrief();
                if(!Equals(termTurn,turn) || slot?.Content is not QuantityPanel replacement ||
                    !replacement.IsLoaded || replacement.Children[0] is not TextBlock text) return;
                var next=text.Inlines.OfType<Hyperlink>().FirstOrDefault(l=>ReferenceEquals(l.Tag,current));
                if(next!=null) ToggleBrief(replacement,next,current,false);
            });
        };
        return host;
    }

    void LinkWords(TextBlock block,string value,StackPanel host,bool review,Entry? current=null)
    {
        var previous=CurrentBrief.Parent==host ? anchor?.Tag as Entry : null;
        block.Text=value;
        block.Inlines.Clear();
        var seen=new HashSet<string>();
        int start=0;
        var excluded=System.Text.RegularExpressions.Regex.Matches(value,
            @"(?:[A-Za-z]:)?[^，。\s]*[\\/][^，。\s]*|[^，。\s]+\.[A-Za-z]+|(?:错误码|诊断码|玩家名|昵称)[：: ]*[^，。\s）]+");
        for(int i=0;i<value.Length;)
        {
            if(excluded.FirstOrDefault(x=>x.Index==i) is {} skip) { i+=skip.Length; continue; }
            var (word,term)=vocabulary.FirstOrDefault(pair=>value.AsSpan(i).StartsWith(pair.Word,StringComparison.OrdinalIgnoreCase));
            if(term==null) { i++; continue; }
            // Single-character terms are ambiguous in prose. Require a move or counting context.
            if(word.Length==1 && !SingleWord(value,i,word[0])) { i++; continue; }
            if(term!=current && (current==null || seen.Count<2) && seen.Add(term.Id))
            {
                // A leading empty run keeps the first hyperlink inside WPF text ranges.
                if(i>start || i==0) block.Inlines.Add(new Run(value[start..i]));
                var line=new TextDecoration{Location=TextDecorationLocation.Underline,
                    Pen=new Pen(Ink("#639784"),1){DashStyle=DashStyles.Dot},
                    PenThicknessUnit=TextDecorationUnit.Pixel};
                var link=new Hyperlink(){
                    Tag=term,Focusable=true,Foreground=Ink("#116347"),TextDecorations=new(){line},
                    ToolTip="查看“"+term.Name+"”的简释"};
                link.Click+=(_,_)=>ToggleBrief(host,link,term,review);
                if(previous==term) anchor=link;
                block.Inlines.Add(link);
                link.Inlines.Add(new Run(value.Substring(i,word.Length)));
                start=i+word.Length;
            }
            i+=word.Length;
        }
        block.Inlines.Add(new Run(value[start..]));
        if(host is QuantityPanel panel) panel.Track(block,value);
        if(previous!=null && !seen.Contains(previous.Id)) CloseBrief();
    }

    static bool SingleWord(string text,int i,char word)
    {
        if(text.Length==1) return true;
        char next=i+1<text.Length ? text[i+1] : ' ';
        char prior=i>0 ? text[i-1] : ' ';
        return word switch
        {
            '吃' or '碰'=>char.IsWhiteSpace(next) || char.IsPunctuation(next) ||
                "一二三四五六七八九东南西北白发中赤牌碰杠".Contains(next) || char.IsDigit(next),
            '番' or '符'=>next!='话' && (char.IsDigit(prior) || "一二三四五六七八九十几".Contains(prior) || next=='数'),
            '壁'=>prior!='隔' && next!='纸',
            _=>true
        };
    }

    void OpenLibrary(IInputElement source,Entry? term,bool review)
    {
        if(Busy || reading || desk==null) return;
        origin=source;
        originOffset=PageScroll()?.VerticalOffset??0;
        sourceAnchor=anchor;
        anchor=null;
        reading=true;
        fromReview=review;
        BuildLibrary(term);
    }

    void ReturnToSource()
    {
        CloseBrief();
        if(sourceAnchor!=null)
        {
            // Restore the source explanation and its trigger when returning to review.
            anchor=sourceAnchor;
            sourceAnchor=null;
        }
        trail.Clear();
        Content=desk;
        reading=false;
        var target=origin;
        var offset=originOffset;
        origin=null;
        PageScroll()?.ScrollToVerticalOffset(offset);
        // The original visual tree is not attached until WPF processes Content.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>
        {
            if(reading || Content!=desk || target==null) return;
            if(target.Focus()) PageScroll()?.ScrollToVerticalOffset(offset);
        });
    }
}
