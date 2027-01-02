using MahjongCodex.Replay;
using static MahjongCodex.Practice.PracticeText;

namespace MahjongCodex.Practice;

public static class PracticeReview
{
    internal static string RoundLabel(PracticeRound r)
    {
        var wind = r.Wind switch { "E" => "东", "S" => "南", "W" => "西", _ => "北" };
        return $"{wind}{r.Number}局 {r.Honba}本场";
    }

    internal static string Round(PracticeRound r, int self)
    {
        var outcome = r.Result switch {
            "win" => "本人和牌", "deal_in" => "本人放铳", "draw" => "流局", "other" => "他家和牌", _ => "结果不明"
        };
        string change = r.EndScores == null ? "局末未知" :
            $"{r.EndScores[self]}（{r.EndScores[self]-r.Scores[self]:+0;-0;0}）";
        return $"{RoundLabel(r)}  {outcome}  本人 {r.Scores[self]} → {change}";
    }

    static string Tiles(string[] codes) => codes.Length == 0 ? "未记录" : string.Join(" ", codes.Select(TileName));
    internal static string Timing(PracticeDetail d,bool rebuilt=false)
    {
        string kind = d.Kind switch { "riichi" => "立直宣言", "locked" => "立直后摸切", _ => "普通" };
        var timing = $"{kind} · 用时 {d.ThinkMs} ms";
        if (d.MatchMs != null)
        {
            timing += $" · 匹配 {d.MatchMs} ms";
            if(!rebuilt) timing += d.DisplayMs is int ms ? $" · 首显 {ms} ms" : " · 未记录显示";
            if (d.Expired) timing += " · 出牌时已过期";
        }
        else timing += d.MissReason switch
        {
            "repeated_early" => " · 同牌重复，响应早于触发，已隔离",
            "no_window" => " · 无合法决策窗口",
            "no_match" => " · 未收到可核对的当巡参考",
            _ => " · 未记录原因"
        };
        if(rebuilt) return timing+" · 无法确认当时的显示时间";
        if (d.DisplayMs is int shown)
            timing += $" · 首显至出牌 {d.ThinkMs - shown} ms";
        return timing;
    }

    internal const string IssueScope="仅检查实时记录。重建的舍牌无法确认当时的显示情况，仍可在全部舍牌中查看。";
    internal const string ReadError="无法读取这份练习记录。请重新选择记录，或检查存档目录的访问权限。";
    internal const string Empty="这份练习记录没有本人舍牌。";
    internal const string NoMatch="本次筛选没有结果。请选择其他局次或切换到全部舍牌。";

    internal static bool LiveIssue(PracticeGame game,int i)=>
        i<(game.LivePlays??game.Plays.Length) && PracticeFrames.Issue(game.Plays[i],game.Details?[i]);

    public static void Write(long slot, PracticeGame game, bool diff, TextWriter writer, bool issues = false)
    {
        if (issues) writer.WriteLine("提示异常 · 无匹配、无首显、过期或首显距出牌不足250毫秒。"+IssueScope+"下方统计按全场计算。");
        writer.WriteLine($"练习记录 #{slot}   {Mode(game.Format)}  ·  {game.Hands} 局");
        int live = game.LivePlays ?? game.Plays.Length;
        if (game.LivePlays != null)
            writer.WriteLine($"实机舍牌 {live} · 日志重建 {game.Plays.Length-live} · 首显统计仅含实机部分");
        int shownCount=0;
        int changed = 0, missing = 0, index = 0, normal = 0, matched = 0, declared = 0, locked = 0;
        for (int h = 1; h <= game.Hands; h++)
        {
            bool heading = !diff && !issues;
            if (heading && game.Rounds is { } allRounds)
                writer.WriteLine($"\n第 {h} 局   {Round(allRounds[h-1], game.Self)}");
            int turn = 0;
            while (index < game.Plays.Length && game.Plays[index].Hand == h)
            {
                var p = game.Plays[index];
                var d = game.Details?[index];
                index++;
                turn++;
                bool different = PracticeFrames.Different(p);
                if (p.Suggested == null) missing++;
                if (different) changed++;
                if (d?.Kind == "normal") { normal++; if (p.Suggested != null) matched++; }
                if (d?.Kind == "locked") locked++;
                if (d?.Kind == "riichi") declared++;
                if (diff && !different) continue;
                if (issues && !LiveIssue(game,index-1)) continue;
                shownCount++;
                if (!heading && game.Rounds is { } rounds)
                    writer.WriteLine($"\n第 {h} 局   {Round(rounds[h-1], game.Self)}");
                heading = true;
                writer.WriteLine($"第 {h} 局 · 舍牌 {turn}   实际 {Discard(p.Played,p.Drawn)}   Akagi {Discard(p.Suggested,p.SuggestedDrawn)}{(different ? "   有分歧" : "")}");
                if (d == null) continue;
                writer.WriteLine($"  {(index > live ? "日志重建 · " : "")}{Timing(d,index>live)}");
                if (different && p.Played == p.Suggested)
                    writer.WriteLine("  牌面相同，摸切与手切不同。");
                if (d.Tiles.Length > 0)
                    writer.WriteLine(PracticeTiles.RenderChinese(d.Tiles, p.Played, p.Suggested));
                writer.WriteLine($"  手牌 {(d.Tiles.Length == 0 ? "未记录" : "如上")}    摸入 {(d.Draw == null ? "无" : TileName(d.Draw))}    宝牌指示 {Tiles(d.Dora)}");
            }
        }
        if(shownCount==0) writer.WriteLine(index==0?Empty:"本次筛选没有结果。请选择“查看全部”。");
        writer.WriteLine($"\n本人舍牌 {index} 次，分歧 {changed} 次，无匹配 {missing} 次。分歧仅比较舍牌和摸切，不代表失误。");
        if (game.Details is not { } details)
        {
            writer.WriteLine("旧版记录没有时延和动作分类。");
            return;
        }
        string rate = normal == 0 ? "无普通舍牌" : $"{matched}/{normal}（{100.0*matched/normal:F1}%）";
        writer.WriteLine($"普通舍牌匹配 {rate}    立直宣言 {declared}    立直后摸切 {locked}    历史恢复 {game.Recoveries}");
        int quick = details.Count(d => d.DisplayMs is int ms && d.ThinkMs - ms < 250);
        int valid = details.Count(d => d.DisplayMs != null && !d.Expired);
        writer.WriteLine($"有首显且出牌时未过期 {valid}/{live}    首显至出牌不足 250 ms {quick}    已匹配未记录显示 {details.Take(live).Count(d => d.MatchMs != null && d.DisplayMs == null)}");
        int early = details.Count(d => d.MissReason == "repeated_early");
        int absent = details.Count(d => d.MissReason == "no_window");
        int other = details.Count(d => d.MissReason == "no_match");
        if (missing > 0)
            writer.WriteLine($"未匹配明细    重复同牌早到 {early}    无合法窗口 {absent}    其他未匹配 {other}    未记录原因 {missing - early - absent - other}");
        int[] delays = details.Where(d => d.DisplayMs != null).Select(d => d.DisplayMs!.Value).Order().ToArray();
        string latency = delays.Length == 0 ? "无首显样本" :
            $"首显 P95 {delays[(int)Math.Ceiling(delays.Length * .95) - 1]} ms";
        writer.WriteLine($"已匹配 {index-missing}    已输出 {delays.Length}    出牌时已过期 {details.Count(d => d.Expired)}    {latency}");
    }
}
