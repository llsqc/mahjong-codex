using System.Text;
using System.Text.RegularExpressions;

namespace MahjongCodex.Practice;

internal static partial class MahjongTerms
{
    internal sealed record Role(string Label,string[] Codes,int[] Marks);
    internal sealed record Illustration(string Title,Role[] Groups,string Caption);
    internal sealed record Table(string Title,string[] Headers,string[][] Rows);
    internal sealed record Question(string Target,string Prompt);
    internal sealed record Entry(int Number,int Group,string Id,string Name,string Names,string Definition,
        string Example,string Related,string Source,string Rule="",string Topic="",Illustration? Diagram=null,
        Table? Points=null,Question[]? Questions=null)
    {
        public string[] Aliases => Names.Split('|',StringSplitOptions.RemoveEmptyEntries);
        public string[] Links => Related.Split(' ',StringSplitOptions.RemoveEmptyEntries);
    }

    internal static readonly string[] Categories=["牌与牌桌","牌形与待牌","向听与牌效","和牌与振听","舍牌与副露","立直与防守","役种","宝牌与计分","牌局与结算","实战策略"];

    static bool Valid(Entry x)
    {
        if(x.Group<0 || x.Group>=Categories.Length || new[]{x.Id,x.Name,x.Definition,x.Example,x.Source}.Any(string.IsNullOrWhiteSpace)) return false;
        if(x.Points is {} p && (p.Headers.Length==0 || p.Rows.Length==0 || p.Rows.Any(row=>row.Length!=p.Headers.Length))) return false;
        if(x.Diagram is not {} diagram) return true;
        // Before/after and alternative groups may show the same physical tile again.
        return diagram.Groups.Length>0 && diagram.Groups.All(g=>
            !string.IsNullOrWhiteSpace(g.Label) && g.Codes.Length is >0 and <=14 &&
            g.Marks.All(i=>i>=0 && i<g.Codes.Length) &&
            g.Codes.All(code=>Regex.IsMatch(code,"^([0-9][mps]|[1-7]z)$")) &&
            g.Codes.GroupBy(code=>code.Replace('0','5')).All(group=>group.Count()<=4));
    }

    internal static readonly Dictionary<string,Entry> ById=Catalog().Where(Valid)
        .GroupBy(t=>t.Id).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single());

    internal static string Normalize(string text)
    {
        try { text=text.Normalize(NormalizationForm.FormKC); }
        catch(ArgumentException) { return text; }
        return new(text.Where(c=>!char.IsWhiteSpace(c) && c is not ('·' or '_' or '-'))
            .Select(c=>c is >= 'ぁ' and <= 'ゖ' ? (char)(c+96) : char.ToLowerInvariant(c)).ToArray());
    }

    internal static Entry[] Search(string query,int group,ISet<string>? favorites)
    {
        string key=Normalize(query);
        int category=Array.FindIndex(Categories,c=>Normalize(c)==key);
        int Rank(Entry term)
        {
            if(key.Length==0 || key==Normalize(term.Name)) return 0;
            if(category>=0) return term.Group==category ? 1 : 4;
            var words=term.Aliases.Prepend(term.Name).Append(term.Id).Select(Normalize).ToArray();
            if(words.Contains(key)) return 1;
            if(words.Any(x=>x.StartsWith(key,StringComparison.Ordinal))) return 2;
            return words.Any(x=>x.Contains(key,StringComparison.Ordinal)) ? 3 : 4;
        }
        return ById.Values.Where(t=>(group<0 || t.Group==group) && (favorites==null || favorites.Contains(t.Id)))
            .Select(t=>(Term:t,Rank:Rank(t))).Where(x=>x.Rank<4).OrderBy(x=>x.Rank).Select(x=>x.Term).ToArray();
    }
}
