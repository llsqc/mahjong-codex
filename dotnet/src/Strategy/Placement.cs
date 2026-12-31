using System.Collections.Immutable;
using MahjongCodex.Domain;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Strategy;

// Only the confirmed single-win parameters are needed for these conditional scenarios.
public sealed record WinRules(int Target, int ExtraRounds, string Bust, bool RepeatWin, bool WinStop,
    bool SuddenDeath, bool HardCap, ImmutableArray<int> TieOrder);
public sealed record NextHand(string RoundWind, int RoundNumber, int Dealer, int Honba);
public sealed record WinTransition(string Action, string Reason, ImmutableArray<int> Scores,
    int Sticks, ImmutableArray<int> Ranking, NextHand? NextHand);
public sealed record PlacementResult(int Basic, ImmutableArray<int> Deltas, int Before, int After, WinTransition Transition)
{
    public int Gain => Before - After;
}

public sealed record Scenario(int Winner, int? Discarder, ImmutableArray<PlacementResult> Results)
{
    public PlacementResult? Minimum(int place, bool final = false) => place is >= 1 and <= 4
        ? Results.FirstOrDefault(r => r.After <= place && (!final || r.Transition.Action == "end"))
        : throw new ArgumentOutOfRangeException(nameof(place));
    public PlacementResult? MaxHold => Results.LastOrDefault(r => r.Gain >= 0);
    public PlacementResult? FirstDrop => Results.FirstOrDefault(r => r.Gain < 0);
}

public static class Placement
{
    internal static int Basic(int han, int fu) => han switch
    {
        >= 13 => 8000, >= 11 => 6000, >= 8 => 4000, >= 6 => 3000, >= 5 => 2000,
        _ => Math.Min(2000, fu << (han + 2))
    };

    internal static int Payment(int basic, int factor) => checked((basic * factor + 99) / 100 * 100);

    private static IEnumerable<int> Ladder(bool tsumo)
    {
        for (int han = 1; han <= 4; han++)
        {
            for (int fu = 30; fu <= 110; fu += 10) yield return Basic(han, fu);
            if (han == 1) continue;
            yield return Basic(han, 25);
            if (tsumo) yield return Basic(han, 20);
        }
        foreach (int han in new[] { 5, 6, 8, 11, 13 }) yield return Basic(han, 0);
    }

    public static ImmutableArray<Scenario> Scenarios(State state, WinRules rules, IEnumerable<int>? basics = null)
    {
        int[]? values = basics?.Distinct().Order().ToArray();
        if (values is { Length: 0 }) throw new ContractException("empty_ladder");
        var rows = ImmutableArray.CreateBuilder<Scenario>();
        for (int winner = 0; winner < 4; winner++)
        for (int target = 0; target < 4; target++)
        {
            var table = values ?? Ladder(winner == target).Distinct().Order().ToArray();
            rows.Add(new(winner, winner == target ? null : target,
                [.. table.Select(b => Project(state, rules, winner, target, b))]));
        }
        return rows.ToImmutable();
    }

    // Domain.Score carries payment deltas only. Supply the scoring module's basic points and pot separately.
    public static PlacementResult Settle(State state, WinRules rules, Action action, Score score, int basic, int pot)
    {
        state.ValidateAction(action);
        if (action.Kind is not ("ron" or "tsumo")) throw new ContractException("win_required");
        var result = Project(state, rules, state.Self, action.Move.Target!.Value, basic);
        if (pot != checked(state.Sticks * 1000) || !score.Deltas.SequenceEqual(result.Deltas))
            throw new ContractException("payment_mismatch");
        return result;
    }

    private static PlacementResult Project(State s, WinRules r, int winner, int target, int basic)
    {
        if (s.Dealer is not int dealer || s.Honba is not int honba || s.Sticks is not int sticks || s.Scores.Contains(null))
            throw new ContractException("unknown_snapshot");
        if (s.MatchFormat == "unknown" || s.RoundWind == null || s.RoundNumber == null)
            throw new ContractException("unknown_calendar");
        int last = s.MatchFormat == "east_only" ? 3 : 7;
        int index = "ESWN".IndexOf(s.RoundWind) * 4 + s.RoundNumber.Value - 1;
        int offset = index - last;
        if (r.Bust is not ("negative" or "nonpositive" or "off") || r.ExtraRounds < 0 ||
            r.ExtraRounds >= 16 - last || r.TieOrder.IsDefault || !r.TieOrder.Order().SequenceEqual([0, 1, 2, 3]))
            throw new ContractException("rules");
        if (offset > r.ExtraRounds) throw new ContractException("outside_schedule");
        if (basic <= 0) throw new ContractException("integer");
        int[] deltas = new int[4];
        bool tsumo = winner == target;
        for (int payer = 0; payer < 4; payer++)
        {
            if (payer == winner || !tsumo && payer != target) continue;
            int factor = tsumo ? (dealer == payer || winner == dealer ? 2 : 1) : winner == dealer ? 6 : 4;
            int amount = checked(Payment(basic, factor) + (tsumo ? 100 : 300) * honba);
            deltas[payer] = -amount;
            deltas[winner] = checked(deltas[winner] + amount);
        }
        int[] scores = s.Scores.Select((v, i) => checked(v!.Value + deltas[i])).ToArray();
        scores[winner] = checked(scores[winner] + sticks * 1000);
        int before = r.TieOrder.OrderByDescending(i => s.Scores[i]).ToList().IndexOf(s.Self) + 1;
        var ranking = r.TieOrder.OrderByDescending(i => scores[i]).ToImmutableArray();
        bool reached = scores[ranking[0]] >= r.Target;
        bool repeat = winner == dealer && r.RepeatWin;
        string? reason = offset switch
        {
            _ when r.Bust == "negative" && scores.Min() < 0 || r.Bust == "nonpositive" && scores.Min() <= 0 => "bust",
            < 0 => null,
            > 0 when offset == r.ExtraRounds && r.HardCap => "extension_limit",
            > 0 when repeat && r.SuddenDeath && reached => "target",
            0 when repeat && r.WinStop && reached && ranking[0] == dealer => "dealer_stop",
            _ when repeat => null,
            _ when reached => "target",
            _ when offset == r.ExtraRounds => offset == 0 ? "no_extension" : "extension_limit",
            _ => null
        };
        int next = repeat ? index : index + 1;
        string action = reason != null ? "end" : repeat ? "repeat" : next > last ? "extend" : "advance";
        NextHand? hand = reason != null ? null : new("ESWN"[next / 4].ToString(), next % 4 + 1,
            repeat ? dealer : (dealer + 1) % 4, repeat ? checked(honba + 1) : 0);
        return new(basic, [.. deltas], before, ranking.IndexOf(s.Self) + 1,
            new(action, reason ?? "win", [.. scores], 0, ranking, hand));
    }
}
