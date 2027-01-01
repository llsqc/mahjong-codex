using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Tiles;

namespace MahjongCodex.WebFlow;

// Only read projected events already accepted by Tracker. Never infer payment
// from a winning tile, or use the proposed next hand as settlement evidence.
internal static class BetweenHands
{
    private static int Number(JsonElement e, string key) => e.GetProperty(key).GetInt32();

    private static int[] Four(JsonElement e, string key)
    {
        var a = e.GetProperty(key);
        if (a.GetArrayLength() != 4) throw new FormatException();
        return a.EnumerateArray().Select(v => v.GetInt32()).ToArray();
    }

    public static bool Continues(List<JsonElement> prefix, int start, JsonElement next)
    {
        try { return Verify(prefix, start, next); }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or
            FormatException or OverflowException) { return false; }
    }

    // Replay only this accepted hand, without decisions. Match length does not
    // enter tile counts or shanten. The projected wire events carry no inner seq.
    private static bool SelfReady(List<JsonElement> prefix, int start)
    {
        var tracker = new Tracker(new(TableSourceKind.AkagiLog, 1), "boundary", "hanchan");
        long seq = 0;
        TableSnapshot Feed(JsonElement e) => tracker.Feed(new WebRow(RowKind.MjaiEvent, 1, ++seq,
            TimeSpan.Zero, false, JsonSerializer.SerializeToElement(new { kind = "mjai_event", @event = e })));
        Feed(prefix[0]);
        for (int i = start; i < prefix.Count - 2; i++) Feed(prefix[i]);
        var state = Feed(prefix[^2]).State!;
        if (state.Remaining != 0 || state.EffectiveCount != 13) throw new FormatException();
        return new TileMath().Calculate(state).Minimum == 0;
    }

    private static bool Verify(List<JsonElement> prefix, int start, JsonElement next)
    {
        var opening = prefix[start];
        int dealer = Number(opening, "oya"), number = Number(opening, "kyoku");
        int honba = Number(opening, "honba"), sticks = Number(opening, "kyotaku");
        const string winds = "ESWN";
        string? wind = opening.GetProperty("bakaze").GetString();
        if (wind is not { Length: 1 } || !winds.Contains(wind[0]) || dealer is < 0 or > 3 ||
            number is < 1 or > 4 || honba < 0 || sticks < 0 || prefix.Count < start + 3) return false;

        var scores = Four(opening, "scores");
        var declared = new HashSet<int>();
        int draws = 0;
        for (int i = start + 1; i < prefix.Count - 2; i++)
        {
            var e = prefix[i];
            switch (e.GetProperty("type").GetString())
            {
                case "start_game" or "start_kyoku" or "end_kyoku" or "end_game":
                case "hora" or "ryukyoku": return false; // No unambiguous single settlement.
                case "tsumo": draws++; break;
                case "reach_accepted":
                    int seat = Number(e, "actor");
                    if (seat is < 0 or > 3 || !declared.Add(seat) || scores[seat] < 1000) return false;
                    scores[seat] -= 1000;
                    sticks = checked(sticks + 1);
                    if (e.TryGetProperty("scores", out _) && !scores.SequenceEqual(Four(e, "scores"))) return false;
                    if (e.TryGetProperty("deltas", out _) &&
                        !Four(e, "deltas").SequenceEqual(Enumerable.Range(0, 4).Select(j => j == seat ? -1000 : 0)))
                        return false;
                    break;
            }
        }

        var result = prefix[^2];
        bool draw = result.GetProperty("type").GetString() == "ryukyoku";
        if (!draw && result.GetProperty("type").GetString() != "hora") return false;
        if (draws is < 1 or > 70) return false;
        bool hasDelta = result.TryGetProperty("deltas", out _);
        if (!hasDelta && !result.TryGetProperty("scores", out _)) return false;
        int[] delta = hasDelta ? Four(result, "deltas") :
            Four(result, "scores").Zip(scores, (a, b) => checked(a - b)).ToArray();
        var final = scores.Zip(delta, (s, d) => checked(s + d)).ToArray();
        if (result.TryGetProperty("scores", out _) && !final.SequenceEqual(Four(result, "scores"))) return false;

        bool repeat;
        if (draw)
        {
            if (draws != 70 || (result.TryGetProperty("reason", out var reason) && reason.GetString() != "exhaustive") ||
                prefix[^3].GetProperty("type").GetString() is not ("dahai" or "reach_accepted")) return false;
            bool selfReady = SelfReady(prefix, start);
            if (delta.All(d => d == 0))
            {
                // A zero exchange alone cannot distinguish four ready hands from none.
                if (declared.Count != 0 && !selfReady) return false;
                repeat = selfReady;
            }
            else
            {
                int ready = delta.Count(d => d > 0);
                if (ready is 0 or 4 || delta.Any(d => d != 3000 / ready && d != -3000 / (4 - ready)) ||
                    declared.Any(i => delta[i] <= 0) || selfReady != (delta[Number(prefix[0], "id")] > 0)) return false;
                repeat = delta[dealer] > 0;
            }
        }
        else
        {
            int winner = Number(result, "actor"), target = Number(result, "target");
            if (winner is < 0 or > 3 || target is < 0 or > 3 || delta.Any(d => d % 100 != 0) ||
                delta.Sum(d => (long)d) != 1000L * sticks || delta[winner] <= 1000L * sticks) return false;
            for (int i = 0; i < 4; i++)
                if (i != winner && (target == winner || target == i ? delta[i] >= 0 : delta[i] != 0)) return false;
            repeat = winner == dealer;
            sticks = 0;
        }

        if (!Four(next, "scores").SequenceEqual(final)) return false;
        if (next.GetProperty("type").GetString() == "end_game")
            return !next.TryGetProperty("deltas", out _) || Four(next, "deltas").All(d => d == 0);
        if (final.Any(s => s < 0)) return false;
        if (!repeat)
        {
            dealer = (dealer + 1) % 4;
            if (++number > 4)
            {
                number = 1;
                int index = winds.IndexOf(wind[0]) + 1;
                if (index == winds.Length) return false;
                wind = winds[index].ToString();
            }
        }
        return next.GetProperty("bakaze").GetString() == wind && Number(next, "kyoku") == number &&
            Number(next, "oya") == dealer && Number(next, "honba") == (draw || repeat ? checked(honba + 1) : 0) &&
            Number(next, "kyotaku") == sticks;
    }
}
