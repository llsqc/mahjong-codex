using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace MahjongCodex.Practice;

// Keep the original runs, hyperlinks and accessible text. Only reflow a paragraph
// if WPF actually put an amount and its unit on different lines.
internal sealed class QuantityPanel : StackPanel
{
    static readonly Regex Amount=new(
        @"[多少]?[+\-−]?[0-9]+(?:[,，][0-9]{3})*(?:\.[0-9]+)?(?:张|种|点|番|符|次|条|巡|局|场|枚|家|人|本场|向听|毫秒|秒|分钟|ms|%|％)");
    readonly List<(TextPointer First,TextPointer Last)> spans=[];
    TextPointer? reviewEnd;
    double width;

    internal void Track(TextBlock text,string source)
    {
        reviewEnd=null;
        spans.Clear();
        foreach(Match match in Amount.Matches(source))
        {
            var a=Locate(text,match.Index);
            var b=Locate(text,match.Index+match.Length-1);
            if(a!=null && b!=null) spans.Add((a,b));
        }
    }

    internal void TrackReviewTitle(TextBlock text)
    {
        string source=text.Text;
        Track(text,source);
        // Keep the last count and its predicate together without changing Text or its runs.
        if(spans.Count>0 && source.EndsWith("次与参考不同",StringComparison.Ordinal) &&
            Locate(text,source.Length-1) is {} end)
        {
            reviewEnd=end;
            spans[^1]=(spans[^1].First,end);
        }
    }

    static TextPointer? Locate(TextBlock text,int index)
    {
        for(var p=text.ContentStart;p!=null;p=p.GetNextContextPosition(LogicalDirection.Forward))
        {
            if(p.GetPointerContext(LogicalDirection.Forward)!=TextPointerContext.Text) continue;
            int length=p.GetTextRunLength(LogicalDirection.Forward);
            if(index<length) return p.GetPositionAtOffset(index,LogicalDirection.Forward);
            index-=length;
        }
        return null;
    }

    protected override Size MeasureOverride(Size available)
    {
        width=available.Width;
        var size=base.MeasureOverride(available);
        if(spans.Count==0 || !double.IsFinite(width) || width<=0 || Children.Count==0 || Children[0] is not TextBlock text)
            return size;
        for(int pass=0;pass<(reviewEnd==null ? 18 : 40);pass++)
        {
            text.Arrange(new Rect(0,0,width,text.DesiredSize.Height));
            double limit=width;
            foreach(var (first,last) in spans)
            {
                var a=first.GetCharacterRect(LogicalDirection.Forward);
                var b=last.GetCharacterRect(LogicalDirection.Forward);
                if(a.IsEmpty || b.IsEmpty || Math.Abs(a.Y-b.Y)<1) continue;
                // A first-line break cannot move until the previous character no
                // longer fits. Later lines can move as their predecessors reflow.
                var edge=last.GetCharacterRect(LogicalDirection.Backward);
                limit=width-text.FontSize*.18;
                if(last==reviewEnd && a.Y<text.FontSize)
                    limit=Math.Min(limit,a.X+text.Margin.Left+text.Margin.Right+1);
                else if(a.Y<text.FontSize && edge.Y==a.Y)
                    limit=Math.Min(limit,edge.X+text.Margin.Left+text.Margin.Right-1);
                break;
            }
            if(limit>=width || limit<available.Width*.66) break;
            width=limit;
            size=base.MeasureOverride(new Size(width,available.Height));
        }
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        base.ArrangeOverride(new Size(Math.Min(width,finalSize.Width),finalSize.Height));
        return finalSize;
    }
}
