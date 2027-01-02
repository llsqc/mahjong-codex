using System.Windows;
using System.Windows.Controls;
using MahjongCodex.Desktop.Theme;
using static MahjongCodex.Practice.MahjongTerms;

namespace MahjongCodex.Practice;

public sealed partial class PracticePane
{
    static class KnowledgeExamples
    {
        static readonly Type? view=typeof(TileFace).Assembly.GetType("MahjongCodex.Desktop.Theme.KnowledgeView");
        internal static readonly Func<string[],string[][],int[][],FrameworkElement>? Groups=
            view?.GetMethod("Groups",[typeof(string[]),typeof(string[][]),typeof(int[][])])?
                .CreateDelegate<Func<string[],string[][],int[][],FrameworkElement>>();
        internal static readonly Func<string[],string[][],FrameworkElement>? Table=
            view?.GetMethod("Table",[typeof(string[]),typeof(string[][])])?
                .CreateDelegate<Func<string[],string[][],FrameworkElement>>();
    }

    FrameworkElement ExampleGroups(Illustration example)
    {
        var roles=example.Groups;
        if(KnowledgeExamples.Groups is {} render)
            return render(roles.Select(r=>r.Label).ToArray(),roles.Select(r=>r.Codes).ToArray(),roles.Select(r=>r.Marks).ToArray());

        var fallback=new StackPanel();
        foreach(var role in roles)
        {
            var cards=role.Codes.Select((code,i)=>
            {
                string name=MoveText(PracticeText.TileName(code));
                return role.Marks.Contains(i) ? "【"+name+"】" : name;
            });
            fallback.Children.Add(Light(role.Label+"　"+string.Join(" ",cards)));
        }
        return Felt(fallback);
    }

    FrameworkElement ExampleTable(Table table)
    {
        if(KnowledgeExamples.Table is {} render) return render(table.Headers,table.Rows);
        var fallback=new StackPanel();
        foreach(var row in table.Rows)
            fallback.Children.Add(Text(string.Join("　",table.Headers.Zip(row,(h,v)=>h+" "+v))));
        return Panel(fallback);
    }
}
