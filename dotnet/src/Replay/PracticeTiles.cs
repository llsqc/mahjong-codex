using MahjongCodex.Domain;

namespace MahjongCodex.Replay;

/// <summary>A tile code identifies a face, not a particular physical copy.</summary>
public static class PracticeTiles
{
    public static string Render(string[] tiles, string? played, string? suggested) =>
        Diagram(tiles, played, suggested, chinese: false);

    public static string RenderChinese(string[] tiles, string? played, string? suggested) =>
        Diagram(tiles, played, suggested, chinese: true);

    private static string Diagram(string[] tiles, string? played, string? suggested, bool chinese)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (tiles.Length > 14) throw new ArgumentOutOfRangeException(nameof(tiles));
        var hand = tiles.Select(code => new Tile(code).Code).ToArray();
        if (played != null) _ = new Tile(played);
        if (suggested != null) _ = new Tile(suggested);
        if (hand.Length == 0) return chinese ? "[手牌缺失]" : "[Hand unavailable]";

        int actual = Array.IndexOf(hand, played);
        int advice = Array.IndexOf(hand, suggested);
        if (chinese) return Chinese(hand, actual, advice, played != null, suggested != null);
        var faces = hand.Select(Face).ToArray();
        string Row(Func<int, string> cell) =>
            string.Concat(Enumerable.Range(0, hand.Length).Select(i => "|" + cell(i) + "|"));
        string border = string.Concat(Enumerable.Repeat("+---+", hand.Length));
        string legend = "P=Played  S=Suggested  B=Both  *=Red five";
        if (played != null && actual < 0) legend += "  P absent";
        if (suggested != null && advice < 0) legend += "  S absent";

        return string.Join(Environment.NewLine, border,
            Row(i => faces[i].Rank), Row(i => faces[i].Suit), border,
            Row(i => i == actual ? (i == advice ? " B " : " P ") : i == advice ? " S " : "   "),
            border, legend);
    }

    // Four display columns per face, with a shared divider. A full hand occupies 71 columns.
    private static string Chinese(string[] hand, int actual, int advice, bool hasPlayed, bool hasSuggested)
    {
        string Row(Func<int, string> cell) =>
            "|" + string.Join("|", Enumerable.Range(0, hand.Length).Select(cell)) + "|";
        string border = "+" + string.Concat(Enumerable.Repeat("----+", hand.Length));
        string legend = "实=实际舍牌  荐=建议舍牌  同=两者相同";
        if (hasPlayed && actual < 0) legend += "  实际牌未找到";
        if (hasSuggested && advice < 0) legend += "  建议牌未找到";
        return string.Join(Environment.NewLine, border,
            Row(i => ChineseRank(hand[i])),
            Row(i => hand[i][1] switch { 'm' => " 万 ", 'p' => " 筒 ", 's' => " 索 ", _ => " 字 " }),
            border,
            Row(i => i == actual ? (i == advice ? " 同 " : " 实 ") : i == advice ? " 荐 " : "    "),
            border, legend);
    }

    private static string ChineseRank(string code)
    {
        if (code[0] == '0') return "赤五";
        string ranks = code[1] == 'z' ? "东南西北白发中" : "一二三四五六七八九";
        return $" {ranks[code[0] - '1']} ";
    }

    private static (string Rank, string Suit) Face(string code)
    {
        if (code[1] == 'z')
        {
            return code[0] switch
            {
                '1' => (" E ", "WND"), '2' => (" S ", "WND"),
                '3' => (" W ", "WND"), '4' => (" N ", "WND"),
                '5' => ("WHT", "DRG"), '6' => ("GRN", "DRG"), _ => ("RED", "DRG")
            };
        }
        return (code[0] == '0' ? " 5*" : $" {code[0]} ",
            code[1] switch { 'm' => "MAN", 'p' => "PIN", _ => "SOU" });
    }
}
