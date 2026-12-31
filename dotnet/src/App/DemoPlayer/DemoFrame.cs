using System.Collections.Immutable;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;

namespace MahjongCodex.App.Demo;

public sealed record DemoMeld(string Name, ImmutableArray<Tile> Tiles);
public sealed record DemoSeat(string Name, string Points, ImmutableArray<DemoMeld> Melds, ImmutableArray<Discard> River);

public sealed record DemoFrame(string Progress, string Caption, ImmutableArray<PanelTile> Tiles,
    ImmutableArray<DemoSeat> Seats, string Played, string Akagi, string Codex, string Comment,
    string Settlement, string After, string Final, ImmutableArray<string> Highlights)
{
    // Demo v1 fixes self at seat zero, including when no position is available.
    private static readonly string[] SeatsByIndex = ["本人", "下家", "对家", "上家"];
    private const string Unknown = "未知";

    private static string Text(string? value) => string.IsNullOrWhiteSpace(value) ? Unknown : value;
    private static string Scores(ImmutableArray<int> scores) => scores is { IsDefault: false, Length: 4 }
        ? string.Join("　　", scores.Select((score, i) => $"{SeatsByIndex[i]}  {score}")) : Unknown;

    private static string MoveName(string kind) => kind switch
    {
        "discard" => "打", "riichi" => "立直打", "chi" => "吃", "pon" => "碰",
        "daiminkan" => "大明杠", "ankan" => "暗杠", "kakan" => "加杠",
        "ron" => "荣和", "tsumo" => "自摸", "pass" => "过", _ => Unknown
    };

    private static string Describe(Move? move)
    {
        if (move == null) return Unknown;
        var name = MoveName(move.Kind);
        if (move.Tile != null) name += " " + TileLabel.Describe(move.Tile).Name;
        if (move.Tsumogiri is bool drawn) name += drawn ? " · 摸切" : " · 手切";
        if (!move.Consumed.IsEmpty)
            name += "（" + string.Join("、", move.Consumed.Select(t => TileLabel.Describe(t).Name)) + "）";
        return name;
    }

    internal static DemoFrame Create(DemoMatch match, DemoHand hand, DemoTurn turn, int index)
    {
        var state = turn.Entry.Position;
        var draw = state?.Draw is null ? -1 : state.Hand.LastIndexOf(state.Draw);
        ImmutableArray<PanelTile> tiles = state == null ? [] :
            [.. state.Hand.Select((tile, i) => new PanelTile(tile, i == draw, TileMark.None)).OrderBy(t => t.Draw)];
        var seats = ImmutableArray.CreateBuilder<DemoSeat>();
        if (state != null)
        {
            for (int i = 0; i < 4; i++)
            {
                var label = SeatsByIndex[i] + (state.Dealer == i ? " · 庄" : "") +
                    (state.Riichi?[i] == true ? " · 立直" : "");
                var melds = state.Melds[i].Select(m => new DemoMeld(MoveName(m.Kind),
                    m.Tile == null ? m.Consumed : m.Consumed.Add(m.Tile)));
                seats.Add(new(label, state.Scores[i]?.ToString() ?? Unknown,
                    [.. melds], state.Discards[i]));
            }
        }

        var notes = turn.Notes.IsDefault ? [] : turn.Notes.Where(n => n.Seq == turn.Seq).ToArray();
        string Join(Func<DemoNote, string?> field) =>
            Text(string.Join(" · ", notes.Select(field).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()));
        var caption = state == null ? "手牌与牌桌未知" : $"本人手牌    ·    摸牌  {TileLabel.Describe(state.Draw).Name}";
        return new($"第 {index + 1} / {hand.Turns.Length} 巡    ·    事件 {turn.Seq}",
            caption, tiles, seats.ToImmutable(), Describe(turn.Entry.Played?.Move),
            Join(n => n.Akagi), Join(n => n.Codex), Join(n => n.Text),
            Text(hand.Settlement), Scores(hand.ScoresAfter), Scores(match.FinalScores),
            hand.Notes.IsDefaultOrEmpty ? ["未知"] : [.. hand.Notes.Select(n =>
                $"事件 {n.Seq}　{Text(n.Text)}　·　动作注释 {Text(n.Actual)}　·　模拟 Akagi {Text(n.Akagi)} / Codex {Text(n.Codex)}")]);
    }
}
