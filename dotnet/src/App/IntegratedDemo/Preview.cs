using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.App.IntegratedDemo;

public static class Preview
{
    // An explicitly separate exercise, never registered as an event from the match.
    public static DisplaySnapshot ForPanel(DisplaySnapshot frame, TimeSpan now)
    {
        if (!frame.IsPlayback || frame.Demo is not { Mode: "call" } demo) return frame.ForView(now);
        var (tiles, kind, reason) = demo.Exercise switch
        {
            "pon" => (new[] { "0m", "5m", "9s" }, "pon", "碰牌会失去门清，保留手牌选择过。"),
            "daiminkan" => (new[] { "0m", "5m", "5m" }, "daiminkan", "保留暗刻与门清，不开明杠。"),
            _ => (new[] { "3m", "4m", "9s" }, "chi", "保留三万、四万两面搭子，暂不吃牌。")
        };
        var state = State.FromJson(System.Text.Json.JsonSerializer.Serialize(new
        {
            match_format = "east_only", round_wind = "E", round_number = 1, honba = 0, sticks = 0,
            self = 0, dealer = 1, scores = new[] { 25000, 25000, 25000, 25000 }, riichi = new bool[4],
            hand = tiles.Concat(["1m","1m","9p","6p","7p","8p","1s","2s","3s","4s"]),
            draw = (string?)null, discards = new object[][] { [], [], [], [new { tile = "5m" }] },
            melds = new object[][] { [], [], [], [] }, dora_indicators = Array.Empty<string>()
        }));
        var pass = GameAction.FromJson("""{"id":"p","kind":"pass"}""");
        GameAction Call(string type, int count) => GameAction.FromJson(System.Text.Json.JsonSerializer.Serialize(
            new { id = type, kind = type, tile = "5m", consumed = tiles.Take(count), target = 3 }));
        var actions = new List<GameAction> { Call(kind, kind == "daiminkan" ? 3 : 2) };
        if (kind == "daiminkan")
        {
            actions.Add(Call("pon", 2));
            actions.Add(GameAction.FromJson("""{"id":"pair","kind":"pon","tile":"5m","consumed":["5m","5m"],"target":3}"""));
        }
        actions.Add(pass);
        foreach (var action in actions) state.ValidateAction(action);
        var key = new DecisionKey(new(TableSourceKind.AkagiLog, 1),
            $"exercise/{kind}/{demo.MatchTitle}/{demo.HandLabel}/{demo.TurnNumber}");
        var suggestion = new Suggestion(key, pass, AdviceSource.Offline, now, reason);
        return (frame with
        {
            Position = state,
            Demo = demo with { HandLabel = "独立鸣牌练习", Explanation = reason },
            Turn = new(key, TimeSpan.MaxValue, new([.. actions], true, []), false, suggestion)
        }).ForView(now);
    }
}
