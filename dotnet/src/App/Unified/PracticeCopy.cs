using MahjongCodex.Replay;
using System.Text.RegularExpressions;

namespace MahjongCodex.Practice;

public sealed partial class PracticePane
{
    string? analysisStatus;

    static string MoveText(string move)
    {
        for(int n=1;n<=9;n++)
            foreach(char suit in "万筒索")
                move=move.Replace($"{n}{suit}",$"{"一二三四五六七八九"[n-1]}{suit}");
        return move.Replace("手切 ","手切").Replace("摸切 ","摸切").Replace("打 ","打出");
    }

    // The note is already checked against its decision and reference by Session.
    // Only separate its fixed source prefix and reason for display. Never derive facts from prose.
    static string ReviewReason(string choice,string reason)
    {
        // Match only the two fixed prefixes emitted by Evidence.Check. Keep any following defense clauses.
        var match=Regex.Match(reason,
            @"^(?:舍牌|(?:立直)?打出(?<tile>[0-9][mps]|[1-7]z))后向听数为([0-8])，改善牌中未见(0|[1-9][0-9]{0,2})张（含他家暗手等）。");
        if(!match.Success) return reason;
        if(match.Groups["tile"].Value is {Length:>0} tile &&
            !choice.EndsWith(MoveText(PracticeText.TileName(tile)),StringComparison.Ordinal)) return reason;
        int distance=match.Groups[1].Value[0]-'0';
        string shape=distance==0 ? "听牌" : $"是{"一二三四五六七八"[distance-1]}向听";
        return $"若{choice}，手牌会{shape}，未见的有效进张最多有{match.Groups[2].Value}张。"+reason[match.Length..];
    }

    static string AdviceText(Session.AnalysisNote note,bool review)
    {
        string local=MoveText(note.Akagi);
        if(note.Codex==null) return $"Akagi 建议{local}。";
        const string prefix="Codex · ";
        if(!note.Codex.StartsWith(prefix,StringComparison.Ordinal)) return $"Akagi 建议{local}。"+note.Codex;
        var parts=note.Codex[prefix.Length..].Split("    ",2);
        string choice=MoveText(parts[0]);
        string summary=choice==local ? $"Akagi 和 Codex 都建议{choice}。" :
            $"Codex 建议{choice}，Akagi 建议{local}。";
        return review && parts.Length==2 ? summary+ReviewReason(choice,parts[1]) : summary;
    }

    static string AnalysisCopy(Session session,string? status,bool joint,bool core,bool pending,string? failure,bool expired)
    {
        const string pausedPrefix="本场 Codex 暂停（";
        const string pausedSuffix="）· 仅显示 Akagi";
        string? pause=status!=null && status.StartsWith(pausedPrefix,StringComparison.Ordinal) &&
            status.EndsWith(pausedSuffix,StringComparison.Ordinal) ?
            $"本场联合分析已暂停。接下来只显示 Akagi 的建议。（原因：{status[pausedPrefix.Length..^pausedSuffix.Length]}）" : null;
        string line;
        if(session.Note is {} note)
        {
            bool review=expired || session.Flow.Suggestion==null;
            line=(review ? "本巡建议已失效，仅供回看。当时 " : session.PreviousNote!=null ? "本巡 " : "")+AdviceText(note,review);
            if(!review && joint && note.Codex==null)
            {
                if(status=="Codex 分析中") line=line.TrimEnd('。')+"，Codex 还在分析。";
                else line+=pause??status switch
                {
                    "Codex 未返回有效建议（timeout）· 仅显示 Akagi"=>"Codex 未能在本巡时限内返回结果，当前仍显示 Akagi 的建议。（错误码：timeout）",
                    { } failureText when failureText.StartsWith("Codex 未返回有效建议（",StringComparison.Ordinal) =>
                        failureText.Replace("· 仅显示 Akagi","。本巡仍显示 Akagi 的建议。"),
                    _=>status
                };
            }
        }
        else if(pause!=null) line=pause;
        else line=expired ? "本巡建议已失效。" : pending || status=="等待本巡 Akagi 参考"
            ? "正在等待本巡的 Akagi 参考。" : status??(core ? "正在使用本地 Akagi。" : "当前以只读方式读取原版 Akagi 日志。");
        if(session.PreviousNote is {} previous)
        {
            line+="\n"+(pending && previous.Codex==null ? "上一巡 " : "上一巡仅供回看。当时 ")+AdviceText(previous,true);
            if(previous.Codex==null)
                line+=pending ? "Codex 对上一巡的分析尚未完成，结果仅供回看。" :
                    failure!=null ? $"Codex 未返回上一巡的有效建议（{failure}）。" : "";
        }
        return line;
    }

    static string ReviewTitle(PracticeDiscard p)=>
        p.Suggested==null ? "缺少 Akagi 参考" :
        p.Played!=p.Suggested ? "舍牌不同" :
        p.SuggestedDrawn==null ? "舍牌相同，出牌方式未知" :
        p.Drawn!=p.SuggestedDrawn ? "舍牌相同，出牌方式不同" : "舍牌和出牌方式一致";

    static string ReviewCopy(PracticeDiscard p,PracticeDetail? detail,bool rebuilt)
    {
        string actual=MoveText(PracticeText.Discard(p.Played,p.Drawn));
        string reference=MoveText(PracticeText.Discard(p.Suggested,p.SuggestedDrawn));
        string text=p.Suggested==null ? $"你{actual}。本巡未匹配到 Akagi 的建议，无法比较。" :
            p.Played!=p.Suggested ? $"你{actual}，Akagi 当时建议{reference}。" :
            p.SuggestedDrawn==null ? $"你{actual}。Akagi 也选择了这张牌，记录中缺少出牌方式，无法比较。" :
            p.SuggestedDrawn==p.Drawn ? $"你{actual}，与 Akagi 当时的建议一致。" :
            $"你{actual}，Akagi 建议{reference}。两方选择了同种牌，但出牌方式不同。";
        if(detail==null || detail.Tiles.Length==0) text+="这份记录没有保存手牌，无法比较两种打法的进张。";
        if(detail==null || rebuilt) return text;
        if(detail.Expired) return text+"出牌时建议已过期。";
        if(p.Suggested!=null && detail.DisplayMs==null) return text+"记录中没有首次显示时间。";
        return text;
    }
}
