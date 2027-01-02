using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MahjongCodex.Desktop.Theme;

namespace MahjongCodex.Practice;

public sealed partial class PracticePane
{
    sealed record Term(string Name,string Category,string Alias,string Definition,string Limit,
        string[] Tiles,int Key,string Example,string Reading,int Related);

    static readonly Term[] terms=[
        new("现物","防守","現物 · げんぶつ",
            "某家自己打过的牌，对这家就是现物。对方受舍牌振听限制，不能荣和这张牌。",
            "现物只针对特定一家，另外两家仍可能荣和。",
            ["2p","4m","7s"],1,"对家牌河节选　二筒、四万、七索。标出的四万是对家的现物。",
            "如果你也有四万，打出它可以避开对家的荣和。决定之前，还要分别检查上家和下家的牌河。",1),
        new("筋","防守","筋 · すじ",
            "同一花色中相差三的两张数牌，可能是同一个两面搭子的两端。利用这种关系判断待牌，叫作看筋。",
            "筋只能排除对应的两面荣和，不能排除嵌张、单骑等其他待牌。",
            ["1m","4m","7m"],1,"筋的示意　一万、四万、七万。假设对家打过标出的四万。",
            "对家若用二三万听一四万，或用五六万听四七万，都会因打过四万而振听。但对家仍可能单骑一万。",2),
        new("两面","牌形与待牌","両面 · りゃんめん",
            "同一花色的两张连续数牌，如果两端都能补成顺子，就构成两面搭子。",
            "一二万只能靠三万补成顺子，属于边张。两面也不保证两端都还有牌可摸。",
            ["3m","4m","5m","6m"],0,"局部搭子　四五万。标出的三万和右侧的六万分别是两端的进张。",
            "摸到三万可以组成三四五万，摸到六万可以组成四五六万。判断进张时还要扣除已经看见的牌。",0)
    ];
    readonly StackPanel brief=new();
    readonly Stack<(int Index,double Offset)> trail=new();
    Button? anchor;
    Button? origin;
    int article;
    double originOffset;
    MahjongCodex.Domain.DecisionKey? termTurn;
    bool reading,fromReview;

    ScrollViewer? PageScroll()
    {
        var tabs=(TabControl)owner.FindName("Surface");
        return tabs.Template?.FindName("Scroll",tabs) as ScrollViewer;
    }

    void CloseBrief(bool focus=false)
    {
        brief.Children.Clear();
        if(focus) anchor?.Focus();
        anchor=null;
    }

    void ResetReading()
    {
        CloseBrief();
        termTurn=null;
        trail.Clear();
        origin=null;
        reading=false;
        Content=desk;
        if(brief.Parent is StackPanel parent) parent.Children.Remove(brief);
    }

    void TermKey(KeyEventArgs e)
    {
        if(e.Key!=Key.Escape) return;
        if(reading) Back();
        else if(anchor!=null) CloseBrief(true);
        else return;
        e.Handled=true;
    }

    Button LibraryButton(bool review)
    {
        var button=Button("麻将知识库",()=>{});
        button.Click+=(_,_)=>OpenLibrary(button,article,review);
        return button;
    }

    WrapPanel TermRow(bool review)
    {
        var row=new WrapPanel();
        row.Children.Add(Text(review?"复盘术语":"本巡术语","Caption"));
        foreach(var i in Enumerable.Range(0,terms.Length))
        {
            var term=terms[i];
            var button=Button(term.Name,()=>{});
            button.Click+=(_,_)=>
            {
                bool toggle=anchor==button;
                CloseBrief();
                if(toggle) return;
                anchor=button;
                var actions=new WrapPanel();
                actions.Children.Add(Button("收起",()=>CloseBrief(true)));
                if(review) actions.Children.Add(Button("查看完整词条",()=>OpenLibrary(button,i,true)));
                brief.Children.Add(Text(term.Definition+term.Limit));
                brief.Children.Add(actions);
            };
            row.Children.Add(button);
        }
        return row;
    }

    void OpenLibrary(Button source,int index,bool review)
    {
        if(Busy || reading || desk==null) return;
        origin=source;
        originOffset=PageScroll()?.VerticalOffset??0;
        reading=true;
        fromReview=review;
        RenderArticle(index,0);
    }

    void Back()
    {
        if(trail.TryPop(out var previous))
        {
            RenderArticle(previous.Index,previous.Offset);
            return;
        }
        ReturnToSource();
    }

    void ReturnToSource()
    {
        trail.Clear();
        Content=desk;
        reading=false;
        origin?.Focus();
        origin=null;
        PageScroll()?.ScrollToVerticalOffset(originOffset);
    }

    void RenderArticle(int index,double offset)
    {
        article=index;
        var term=terms[index];
        var top=new WrapPanel();
        top.Children.Add(Button(fromReview?"返回复盘":"返回对局助手",ReturnToSource));
        top.Children.Add(Text("麻将知识库","Title"));
        top.Children.Add(Text("四人日麻","Caption"));
        var menu=new WrapPanel();
        void Follow(int next)
        {
            if(next==article) return;
            trail.Push((article,PageScroll()?.VerticalOffset??0));
            RenderArticle(next,0);
        }
        if(trail.Count>0) menu.Children.Add(Button("返回上一词",Back));
        foreach(var i in Enumerable.Range(0,terms.Length))
            menu.Children.Add(Button(terms[i].Name,()=>Follow(i),i==index));
        var faces=new StackPanel{Orientation=Orientation.Horizontal};
        for(int i=0;i<term.Tiles.Length;i++)
            faces.Children.Add(new TileFace{Tile=new(term.Tiles[i]),Margin=new(3,9,3,6),
                Mark=i==term.Key?TileMark.Primary:TileMark.None});
        TextBlock Paragraph(string value)
        {
            var block=Text(value);
            block.FontSize=16;
            block.LineHeight=27;
            return block;
        }
        var page=Column(top,menu,Panel(Text(term.Category+"   ·   "+term.Alias,"Caption"),
            Text(term.Name,"Heading"),Paragraph(term.Definition)),
            Felt(Column(new Viewbox{Child=faces,HorizontalAlignment=HorizontalAlignment.Left,
                StretchDirection=StretchDirection.DownOnly},Light(term.Example))),
            Panel(Text("实战用法","Heading"),Paragraph(term.Reading),Text("容易混淆","Heading"),
                Paragraph(term.Limit),Button("相关术语　"+terms[term.Related].Name,()=>Follow(term.Related))));
        page.Margin=new(0,20,0,0);
        Content=page;
        top.Children[0].Focus();
        PageScroll()?.ScrollToVerticalOffset(offset);
    }
}
