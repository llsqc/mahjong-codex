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
        if(r.EndScores==null)
            return $"{RoundLabel(r)}  {outcome}。本局开始时你有{r.Scores[self]:N0}点，记录中缺少局末点数。";
        int change=r.EndScores[self]-r.Scores[self];
        return $"{RoundLabel(r)}  {outcome}  本人 {r.Scores[self]:N0} → {r.EndScores[self]:N0}（{change:+#,0;-#,0;0}）";
    }

    static string Tiles(string[] codes) => codes.Length == 0 ? "未记录" : string.Join(" ", codes.Select(TileName));
    internal static string Timing(PracticeDetail d,bool rebuilt=false)
    {
        string kind = d.Kind switch { "riichi" => "立直宣言", "locked" => "立直后摸切", _ => "普通" };
        var timing = $"{kind} · 用时 {d.ThinkMs} ms";
        if (d.MatchMs != null)
        {
            timing += $" · 匹配 {d.MatchMs} ms";
            if(!rebuilt) timing += d.DisplayMs is int ms ? $" · 首显 {ms} ms" : " · 未记录首次显示时间";
            if (d.Expired) timing += " · 出牌时已过期";
        }
        else timing += d.MissReason switch
        {
            "repeated_early" => " · 同种牌重复出现，收到的建议早于本次动作记录，因此未将它用于这一巡。",
            "no_window" => " · 系统未能确定这一巡的决策时点，无法匹配建议。",
            "no_match" => " · 未收到可核对的当巡参考",
            _ => " · 未记录原因"
        };
        if(rebuilt) return timing+" · 无法确认建议当时的首次显示时间。";
        if (d.DisplayMs is int shown)
            timing += $" · 首显至出牌 {d.ThinkMs - shown} ms";
        return timing;
    }

    internal const string IssueScope="仅检查实时记录。重建的舍牌无法确认当时的显示情况，仍可在全部舍牌中查看。";
    internal const string ReadError="无法读取这份练习记录。请重新选择记录，或检查存档目录的访问权限。";
    internal const string Empty="这份练习记录没有本人舍牌。";
    internal static string NoMatch(PracticeGame game,int hand,bool filtered)
    {
        if(hand==0) return "本场没有符合条件的舍牌。请切换到“全部舍牌”。";
        if(game.Plays.Any(p=>p.Hand==hand))
            return "本局没有符合条件的舍牌。请切换到“全部舍牌”。";
        return filtered ? "本局没有你的舍牌。请选择“全部局次”和“全部舍牌”。" :
            "本局没有你的舍牌。请选择“全部局次”。";
    }

    internal static bool LiveIssue(PracticeGame game,int i)=>
        i<(game.LivePlays??game.Plays.Length) && PracticeFrames.Issue(game.Plays[i],game.Details?[i]);

    public static void Write(long slot, PracticeGame game, bool diff, TextWriter writer, bool issues = false)
        => WriteRecord(slot,game,diff,writer,issues,null);

    internal static void WriteRecord(long slot,PracticeGame game,bool diff,TextWriter writer,bool issues,string? checkpoint)
    {
        if (issues) writer.WriteLine("这里只检查实时记录。没有同巡参考、有计时详情但未记录首次显示时间、出牌时建议已过期，或首次显示后不足250毫秒就出牌，都会列为提示异常。重建部分无法确认当时的显示时间，请在“查看全部”中查阅。下方汇总按全场计算。");
        string title=checkpoint!=null ? $"未完成的练习记录 · {checkpoint}" : slot==0 ? "未完成的练习记录" : $"练习记录 #{slot}";
        writer.WriteLine($"{title}   {Mode(game.Format)}  ·  {game.Hands} 局");
        int live = game.LivePlays ?? game.Plays.Length;
        if(game.LivePlays==0) writer.WriteLine("本场没有实时舍牌记录，无法确认建议当时的首次显示时间。");
        else if (game.LivePlays != null)
            writer.WriteLine($"实时记录{live}次舍牌，日志重建{game.Plays.Length-live}次。首次显示统计仅含实时记录。");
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
        writer.WriteLine($"\n全场共舍牌{index}次，其中{missing}次没有同巡参考，{changed}次与参考不同。分歧只比较打出的牌以及手切、摸切方式，不能据此认定失误。");
        if (game.Details is not { } details)
        {
            writer.WriteLine("旧版记录没有时延和动作分类。");
            return;
        }
        string rate = normal == 0 ? "本场无普通舍牌。" :
            $"普通舍牌中，有同巡参考的占{matched}/{normal}（{100.0*matched/normal:F1}%）。";
        writer.WriteLine($"{rate}另有{declared}次立直宣言、{locked}次立直后摸切。历史恢复次数为{game.Recoveries}。");
        var timed=details.Take(live);
        int quick = timed.Count(d => d.DisplayMs is int ms && d.ThinkMs - ms < 250);
        int valid = timed.Count(d => d.DisplayMs != null && !d.Expired);
        if(live>0)
            writer.WriteLine($"实时记录中，{valid}/{live}次舍牌有首次显示时间且出牌时建议未过期，{quick}次在首次显示后不足250毫秒就出牌。有同巡参考但未记录首次显示时间的有{timed.Count(d=>d.MatchMs!=null && d.DisplayMs==null)}次。");
        int early = details.Count(d => d.MissReason == "repeated_early");
        int absent = details.Count(d => d.MissReason == "no_window");
        int other = details.Count(d => d.MissReason == "no_match");
        if (missing > 0)
            writer.WriteLine($"未匹配明细    同牌重复时建议提前到达 {early}    未确定决策时点 {absent}    其他未匹配 {other}    未记录原因 {missing - early - absent - other}");
        if(live==0)
        {
            writer.WriteLine($"有同巡参考{index-missing}次，记录中有{details.Count(d => d.Expired)}次建议在出牌时已过期。");
            return;
        }
        int[] delays = timed.Where(d => d.DisplayMs != null).Select(d => d.DisplayMs!.Value).Order().ToArray();
        string latency = delays.Length == 0 ? "没有可用的首次显示时间记录。" :
            $"首次显示耗时的第95百分位为{delays[(int)Math.Ceiling(delays.Length * .95) - 1]}毫秒。";
        writer.WriteLine($"有同巡参考{index-missing}次，记录到首次显示时间{delays.Length}次，出牌时建议已过期{details.Count(d => d.Expired)}次。{latency}");
    }
}
