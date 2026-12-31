using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.Replay;

// TASK-044 schedule adapted to the sanitized 089 event envelope. Scores are scenario inputs.
public static class SyntheticMatch
{
    public static IEnumerable<WebRow> Rows(string format, IClock clock)
    {
        long sequence = 0;
        WebRow Row(object data) => new(RowKind.MjaiEvent, 1, ++sequence, clock.Now, true,
            JsonSerializer.SerializeToElement(new { kind = "mjai_event", @event = data }));

        int length = format switch
        {
            "east_only" => 4,
            "hanchan" => 8,
            _ => throw new ArgumentException("format")
        };
        int[] scores = [25000, 25000, 25000, 25000];
        string[] hidden = Enumerable.Repeat("?", 13).ToArray();
        string[][] hands = ["1m 3m 6m 9m 2p 4p 7p 1s 5s 8s E P C".Split(), hidden, hidden, hidden];
        string[] draws = ["4m", "6p", "2s"];
        string[] discards = "N W F 9s 8p 7m 3s 2m 6s 1p 8m 4s".Split();
        yield return Row(new { type = "start_game", id = 0 });
        for (int i = 0; i <= length; i++)
        {
            int round = Math.Min(i, length - 1);
            int dealer = round % 4;
            int honba = i == length ? 1 : 0;
            int winner = i == length - 1 ? dealer : dealer == 1 ? 2 : 1;
            yield return Row(new
            {
                type = "start_kyoku", bakaze = round < 4 ? "E" : "S", kyoku = dealer + 1,
                honba, kyotaku = 0, oya = dealer, scores, tehais = hands, dora_marker = "9p"
            });
            int actor = dealer, own = 0, other = 0;
            while (own < 3 || actor != winner)
            {
                string tile = actor == 0 ? draws[own++] : "?";
                yield return Row(new { type = "tsumo", actor, pai = tile });
                bool manual = actor == 0 && own == 1;
                string discard = actor == 0 ? manual ? "E" : tile : discards[other++];
                yield return Row(new { type = "dahai", actor, pai = discard, tsumogiri = !manual });
                actor = (actor + 1) % 4;
            }
            yield return Row(new { type = "tsumo", actor = winner, pai = "?" });
            var deltas = Enumerable.Range(0, 4).Select(seat =>
                -(dealer == winner || dealer == seat ? 2000 : 1000) - honba * 100).ToArray();
            deltas[winner] -= deltas.Sum();
            yield return Row(new { type = "hora", actor = winner, target = winner, pai = "3p", deltas });
            for (int seat = 0; seat < 4; seat++) scores[seat] += deltas[seat];
            yield return Row(new { type = "end_kyoku" });
        }
        yield return Row(new { type = "end_game" });
    }
}
