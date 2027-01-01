namespace MahjongCodex.Practice;

public static class PracticeText
{
    public static string TileName(string code) => code[1] == 'z' ? "东南西北白发中"[code[0] - '1'].ToString() :
        (code[0] == '0' ? "赤5" : code[0].ToString()) + (code[1] == 'm' ? "万" : code[1] == 's' ? "索" : "筒");
    public static string Discard(string? code, bool? drawn) => code == null ? "无匹配" :
        (drawn == true ? "摸切 " : drawn == false ? "手切 " : "打 ") + TileName(code);
    public static string Mode(string f) => f == "east_only" ? "四人东风" : "四人半庄";

    public static string Advice(MahjongCodex.Domain.Action? action)
    {
        if (action == null) return "等待匹配";
        var m = action.Move;
        if (m.Kind == "discard" && m.Tile != null) return Discard(m.Tile.Code, m.Tsumogiri);
        if (m.Kind == "riichi" && m.Tile != null) return "立直 · " + Discard(m.Tile.Code, m.Tsumogiri);
        var name = m.Kind switch {
            "riichi" => "立直", "chi" => "吃", "pon" => "碰", "ron" => "荣和", "tsumo" => "自摸",
            "daiminkan" => "大明杠", "ankan" => "暗杠", "kakan" => "加杠", "pass" => "过", _ => "未确认"
        };
        return name + (m.Tile == null ? "" : " " + TileName(m.Tile.Code)) +
            (m.Consumed.Length == 0 ? "" : "  使用 " + string.Join(" ", m.Consumed.Select(t => TileName(t.Code))));
    }

    public static string Screen(Session session, string format)
    {
        var flow = session.Flow;
        string title = $"{Mode(format)}  ·  只读练习桌    按 Q 停止";
        if (session.Recovering) return $"{title}\n\n正在核对历史事件，实时参考暂停。\n已接收 {session.Rows} 条事件";
        if (!flow.Active) return $"{title}\n\n已连接，等待新一场开局。请现在开始练习。\n已接收 {session.Rows} 条事件";
        var state = flow.Snapshot?.State;
        string info = state == null ? "等待局面更新" :
            $"座位 {state.Self}    点数 {string.Join(" / ", state.Scores)}\n" +
            $"手牌  {string.Join(" ", state.Hand.Select(t => t == null ? "?" : TileName(t.Code)))}\n" +
            $"宝牌指示  {string.Join(" ", state.DoraIndicators.Select(t => t == null ? "?" : TileName(t.Code)))}";
        var action = flow.Suggestion;
        var banner = action == null ? "等待当前动作" : $"▶  {Advice(action)}";
        return $"{title}\n\n  Akagi 参考   │  {banner}\n\n第 {flow.Hands} 局    已舍牌 {flow.Plays.Count} 次    事件 {session.Rows}    响应 {session.Responses}    恢复 {session.Recoveries}\n{info}";
    }
}
