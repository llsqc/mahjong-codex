using MahjongCodex.Replay;
using static MahjongCodex.Practice.PracticeText;

namespace MahjongCodex.Practice;

public static class PracticeReview
{
    static string Round(PracticeRound r, int self)
    {
        var wind = r.Wind switch { "E" => "东", "S" => "南", "W" => "西", _ => "北" };
        var outcome = r.Result switch {
            "win" => "本人和牌", "deal_in" => "本人放铳", "draw" => "流局", "other" => "他家和牌", _ => "结果不明"
        };
        string change = r.EndScores == null ? "局末未知" :
            $"{r.EndScores[self]}（{r.EndScores[self]-r.Scores[self]:+0;-0;0}）";
        return $"{wind}{r.Number}局 {r.Honba}本场  {outcome}  本人 {r.Scores[self]} → {change}";
    }

    static string Tiles(string[] codes) => codes.Length == 0 ? "未记录" : string.Join(" ", codes.Select(TileName));
    static string Timing(PracticeDetail d)
    {
        string kind = d.Kind switch { "riichi" => "立直宣言", "locked" => "立直后摸切", _ => "普通" };
        var timing = $"{kind} · 用时 {d.ThinkMs} ms";
        if (d.MatchMs != null)
        {
            timing += $" · 匹配 {d.MatchMs} ms";
            timing += d.DisplayMs is int ms ? $" · 首显 {ms} ms" : " · 未记录显示";
            if (d.Expired) timing += " · 出牌时已过期";
        }
        return timing;
    }

    public static void Write(long slot, PracticeGame game, bool diff, TextWriter writer)
    {
        writer.WriteLine($"练习记录 #{slot}   {Mode(game.Format)}  ·  {game.Hands} 局");
        int changed = 0, missing = 0, index = 0, normal = 0, matched = 0, declared = 0, locked = 0;
        for (int h = 1; h <= game.Hands; h++)
        {
            if (game.Rounds is { } rounds)
                writer.WriteLine($"\n第 {h} 局   {Round(rounds[h-1], game.Self)}");
            int turn = 0;
            while (index < game.Plays.Length && game.Plays[index].Hand == h)
            {
                var p = game.Plays[index];
                var d = game.Details?[index];
                index++;
                turn++;
                bool different = p.Suggested != null && (p.Played != p.Suggested || p.Drawn != p.SuggestedDrawn);
                if (p.Suggested == null) missing++;
                if (different) changed++;
                if (d?.Kind == "normal") { normal++; if (p.Suggested != null) matched++; }
                if (d?.Kind == "locked") locked++;
                if (d?.Kind == "riichi") declared++;
                if (diff && !different) continue;
                writer.WriteLine($"第 {h} 局 · 舍牌 {turn}   实际 {Discard(p.Played,p.Drawn)}   Akagi {Discard(p.Suggested,p.SuggestedDrawn)}{(different ? "   有分歧" : "")}");
                if (d == null) continue;
                writer.WriteLine($"  {Timing(d)}");
                writer.WriteLine($"  手牌 {Tiles(d.Tiles)}    摸入 {(d.Draw == null ? "无" : TileName(d.Draw))}    宝牌指示 {Tiles(d.Dora)}");
            }
        }
        writer.WriteLine($"\n本人舍牌 {index} 次，分歧 {changed} 次，无匹配 {missing} 次。分歧仅比较舍牌和摸切，不代表失误。");
        if (game.Details is not { } details)
        {
            writer.WriteLine("旧版记录没有时延和动作分类。");
            return;
        }
        string rate = normal == 0 ? "无普通舍牌" : $"{matched}/{normal}（{100.0*matched/normal:F1}%）";
        writer.WriteLine($"普通舍牌匹配 {rate}    立直宣言 {declared}    立直后摸切 {locked}    历史恢复 {game.Recoveries}");
        int[] delays = details.Where(d => d.DisplayMs != null).Select(d => d.DisplayMs!.Value).Order().ToArray();
        string latency = delays.Length == 0 ? "无首显样本" :
            $"首显 P95 {delays[(int)Math.Ceiling(delays.Length * .95) - 1]} ms";
        writer.WriteLine($"已匹配 {index-missing}    已输出 {delays.Length}    出牌时已过期 {details.Count(d => d.Expired)}    {latency}");
    }
}
