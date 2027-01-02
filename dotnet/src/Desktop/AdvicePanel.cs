using MahjongCodex.Domain;

namespace MahjongCodex.Desktop;

public sealed record AdvicePanel(string Context, string Action, string Reason, string Attribution, string Details)
{
    internal static AdvicePanel Create(string status, State state, Advice advice)
    {
        var source = advice.Source switch { AdviceSource.Cloud => "Codex", AdviceSource.Akagi => "Akagi", _ => "本地" };
        var style = advice.AppliedStyle switch { "balanced" => "均衡", "safe" => "安全", "high_value" => "高打点", _ => "未应用" };
        return new(ContextFor(state),
            Describe(advice.Action.Move), advice.Reason, $"{status} · {source}",
            $"策略 {style}    已用 {advice.Elapsed.TotalSeconds:F1} 秒");
    }

    internal static string ContextFor(State state)
    {
        var format = state.MatchFormat switch { "east_only" => "东风战", "hanchan" => "半庄战", _ => "赛制待确认" };
        var wind = state.RoundWind switch { "E" => "东", "S" => "南", "W" => "西", "N" => "北", _ => "？" };
        var number = "？一二三四"[state.RoundNumber ?? 0];
        return $"{format} · {wind}{number}局 · {state.Honba?.ToString() ?? "？"} 本场";
    }

    internal static string Describe(Move move)
    {
        var verb = move.Kind switch
        {
            "discard" => "打", "riichi" => "立直打", "chi" => "吃", "pon" => "碰",
            "ankan" => "暗杠", "kakan" => "加杠", "daiminkan" => "大明杠",
            "ron" => "荣和", "tsumo" => "自摸", "pass" => "过", _ => throw new ArgumentException()
        };
        List<string> parts = [verb];
        if (move.Tile != null) parts.Add(Name(move.Tile));
        if (!move.Consumed.IsEmpty) parts.Add("用 " + string.Join("、", move.Consumed.Select(Name)));
        if (move.Tsumogiri is bool drawn) parts.Add(drawn ? "摸切" : "手切");
        return string.Join("  ", parts);
    }

    private static string Name(Tile tile)
    {
        var code = tile.Code;
        if (code[1] == 'z') return "东南西北白发中"[code[0] - '1'].ToString();
        return (code[0] == '0' ? "赤五" : "〇一二三四五六七八九"[code[0] - '0'].ToString()) +
            (code[1] switch { 'm' => "万", 'p' => "筒", _ => "索" });
    }
}
