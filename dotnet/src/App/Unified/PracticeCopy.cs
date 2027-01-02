using MahjongCodex.Replay;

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
    static string AdviceText(Session.AnalysisNote note)
    {
        string local=MoveText(note.Akagi);
        if(note.Codex==null) return $"Akagi 建议{local}。";
        const string prefix="Codex · ";
        if(!note.Codex.StartsWith(prefix,StringComparison.Ordinal)) return $"Akagi 建议{local}。"+note.Codex;
        var parts=note.Codex[prefix.Length..].Split("    ",2);
        string choice=MoveText(parts[0]);
        string reason=parts.Length==2 ? parts[1] : "";
        return choice==local ? $"Akagi 和 Codex 都建议{choice}。{reason}" :
            $"Codex 建议{choice}。{reason}Akagi 建议{local}。";
    }

    static string AnalysisCopy(Session session,string? status,bool joint,bool core,bool pending,string? failure,bool expired)
    {
        string line;
        if(session.Note is {} note)
        {
            bool review=expired || session.Flow.Suggestion==null;
            line=(review ? "本巡建议已失效，仅供回看。":"本巡 ")+AdviceText(note);
            if(!review && joint && note.Codex==null)
                line+=status=="Codex 分析中" ? "Codex 正在分析本巡局面。" : status;
        }
        else line=expired ? "本巡建议已失效。" : pending || status=="等待本巡 Akagi 参考"
            ? "正在等待本巡的 Akagi 参考。" : status??(core ? "正在使用本地 Akagi。" : "当前以只读方式读取原版 Akagi 日志。");
        if(session.PreviousNote is {} previous)
        {
            line+="\n上一巡仅供回看。"+AdviceText(previous);
            if(previous.Codex==null)
                line+=pending ? "Codex 仍在分析上一巡。" :
                    failure!=null ? $"Codex 未返回上一巡的有效建议（{failure}）。" : "";
        }
        return line;
    }

    static string ReviewTitle(PracticeDiscard p)=>
        p.Suggested==null ? "缺少 Akagi 参考" :
        p.Played!=p.Suggested ? "舍牌不同" :
        p.SuggestedDrawn==null ? "舍牌相同，出牌方式未知" :
        p.Drawn!=p.SuggestedDrawn ? "舍牌相同，出牌方式不同" : "舍牌和出牌方式一致";

    static string ReviewCopy(PracticeDiscard p,PracticeDetail? detail)
    {
        string actual=MoveText(PracticeText.Discard(p.Played,p.Drawn));
        string reference=MoveText(PracticeText.Discard(p.Suggested,p.SuggestedDrawn));
        string text=p.Suggested==null ? $"你{actual}。本巡未匹配到 Akagi 的建议，无法比较。" :
            $"你{actual}，Akagi 当时建议{reference}。";
        if(detail==null) return text+"旧档没有记录当时的手牌。";
        if(detail.Expired) return text+"出牌时建议已过期。";
        if(p.Suggested!=null && detail.DisplayMs==null) return text+"记录中没有首次显示时间。";
        return text;
    }
}
