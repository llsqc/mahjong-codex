using MahjongCodex.Desktop.Practice;
using MahjongCodex.Replay;
using static MahjongCodex.Practice.PracticeText;

namespace MahjongCodex.Practice;

public static class PracticeFrames
{
    static string Round(string? wind, int? number, int? honba, int hand) =>
        wind == null || number == null ? $"第 {hand} 局" :
        $"{"东南西北"["ESWN".IndexOf(wind, StringComparison.Ordinal)]} {number} 局 · {honba ?? 0} 本场";

    public static BoardFrame Idle(string status, string action, string detail) =>
        new(false, status, "", "", [], -1, -1, -1, action, detail, []);

    // Keep the drawn copy separate. A hand discard must never highlight that copy.
    static int SortKey(string code) => "mpsz".IndexOf(code[1]) * 20 +
        (code[0] == '0' ? 9 : (code[0] - '0') * 2);

    static BoardFrame Place(BoardFrame frame, string? draw, string? played, bool? wasDrawn,
        string? recommendation, bool? discardDraw)
    {
        var concealed = frame.Tiles.ToList();
        int index = draw != null && concealed.Remove(draw) ? concealed.Count : -1;
        concealed.Sort((a,b) => SortKey(a).CompareTo(SortKey(b)));
        int Locate(string? code, bool? drawn) => code == null ? -1 :
            drawn == true ? (code == draw ? index : -1) : concealed.IndexOf(code);
        int actual = Locate(played, wasDrawn);
        int suggested = Locate(recommendation, discardDraw);
        if (index >= 0) concealed.Add(draw!);
        return frame with { Tiles = [.. concealed], DrawIndex = index,
            PlayedIndex = actual, SuggestedIndex = suggested };
    }

    public static BoardFrame Live(Session session) => Live(session,null);

    public static BoardFrame Live(Session session, JointAnalysis? joint)
    {
        if (session.Finished) return Idle("已结束", "练习结束", "已停止读取");
        if (session.Recovering) return Idle("同步中", "正在核对历史", "恢复前暂停所有提示");
        var flow = session.Flow;
        if (!flow.Active) return Idle("已连接", "等待开局", "现在可以开始四人 AI 练习");
        var state = flow.Snapshot?.State;
        if (state == null || state.Hand.Any(t => t == null))
            return Idle("同步中", "等待完整手牌", "当前没有可用参考");
        var reference = flow.Suggestion;
        var decision = joint?.Result is { } result && result.Key == flow.Snapshot?.Key &&
            result.Reference == flow.CurrentReference ? result : null;
        bool waiting = joint?.Thinking == true && reference != null;
        var advice = waiting ? null : decision?.Action ?? reference;
        string source = reference == null ? "实时练习" : joint == null ? (flow.Direct ? "本地 Akagi" : "实时练习") :
            waiting ? "联合分析" : decision != null ? "Codex 建议" : "Akagi 兜底";
        var move = advice?.Move;
        var score = state.Scores[state.Self];
        var frame = new BoardFrame(false, source, Round(state.RoundWind,state.RoundNumber,state.Honba,flow.Hands),
            score.HasValue ? $"{score:N0} 点" : "", state.Hand.Select(t => t!.Code).ToArray(),
            -1, -1, -1, waiting ? "Codex 分析中" : advice != null ? Advice(advice) :
                joint == null && session.DisplayedThisTurn is { } prior ? "本巡已显示（已过期） " + Advice(prior) : "等待当前动作",
            $"本人已舍 {flow.Plays.Count} 次" + (state.Remaining is int left ? $"    ·    余 {left} 张" : ""),
            state.DoraIndicators.Where(t => t != null).Select(t => t!.Code).ToArray());
        return Place(frame, state.Draw?.Code, null, null,
            move?.Kind is "discard" or "riichi" ? move.Tile?.Code : null, move?.Tsumogiri);
    }

    public static bool Different(PracticeDiscard p) =>
        p.Suggested != null && (p.Suggested != p.Played || p.SuggestedDrawn != p.Drawn);

    public static bool Issue(PracticeDiscard p, PracticeDetail? d) =>
        p.Suggested == null || d != null && (d.Expired || d.DisplayMs == null || d.ThinkMs - d.DisplayMs < 250);

    public static BoardFrame Review(PracticeGame game, int i)
    {
        var p = game.Plays[i];
        var d = game.Details?[i];
        var r = game.Rounds?[p.Hand-1];
        string status = p.Suggested == null ? "未匹配" : Different(p) ? "有分歧" : "一致";
        var frame = new BoardFrame(true, status, Round(r?.Wind,r?.Number,r?.Honba,p.Hand),
            r == null ? "" : $"{r.Scores[game.Self]:N0} 点", d?.Tiles ?? [], -1,-1,-1,
            Discard(p.Suggested,p.SuggestedDrawn), $"实际 {Discard(p.Played,p.Drawn)}" +
            (d == null ? "    ·    旧档无手牌" : d.Expired ? "    ·    出牌时已过期" : ""), d?.Dora ?? []);
        return Place(frame,d?.Draw,p.Played,p.Drawn,p.Suggested,p.SuggestedDrawn);
    }
}
