using System.Collections.Immutable;
using MahjongCodex.Domain;

namespace MahjongCodex.Scoring;

public sealed record MatchRules(int? Target, int? ExtraRounds, string? Bust, bool? RepeatWin,
    string? RepeatDraw, bool? RepeatAbort, bool? WinStop, bool? DrawStop, bool? SuddenDeath,
    bool? HardCap, string? FinalPot, ImmutableArray<int>? TieOrder)
{
    internal bool Valid(int last) => Target != null && ExtraRounds >= 0 && ExtraRounds < 16 - last &&
        Bust is "negative" or "nonpositive" or "off" && RepeatDraw is "tenpai" or "always" or "never" &&
        FinalPot is "leader" or "unclaimed" && RepeatWin != null && RepeatAbort != null &&
        WinStop != null && DrawStop != null && SuddenDeath != null && HardCap != null &&
        TieOrder is { IsDefault: false } order && order.Order().SequenceEqual([0, 1, 2, 3]);
}

public sealed record Outcome(string Kind, int? Winner = null, bool? DealerTenpai = null);
public sealed record NextHand(string RoundWind, int RoundNumber, int Dealer, int Honba);
public sealed record Transition(string Action, string Reason, ImmutableArray<int>? Scores = null,
    int? Sticks = null, ImmutableArray<int>? Ranking = null, NextHand? NextHand = null);

public static class Match
{
    private const string Winds = "ESWN";

    private static int? Last(State state) => state.MatchFormat switch
    {
        "east_only" => 3, "hanchan" => 7, _ => null
    };

    private static int? Index(State state) => state.RoundWind is null ? null :
        Winds.IndexOf(state.RoundWind, StringComparison.Ordinal) * 4 + state.RoundNumber - 1;

    public static string Phase(State state) => (Index(state) - Last(state)) switch
    {
        null => "unknown", < 0 => "regular", 0 => "last", _ => "extension"
    };

    // Scores already include hand payments. Only the pot is outstanding.
    public static Transition Resolve(State state, Outcome? result, MatchRules? rules)
    {
        if (Index(state) is not int index || Last(state) is not int last) return new("unknown", "calendar");
        if (rules == null || !rules.Valid(last)) return new("unknown", "rules");
        int offset = index - last;
        if (offset > rules.ExtraRounds) return new("unknown", "outside_schedule");
        if (state.Dealer is not int dealer || state.Honba is not int honba ||
            state.Sticks is not int sticks || state.Scores.Contains(null)) return new("unknown", "snapshot");

        bool? repeat = result switch
        {
            { Kind: "win", Winner: >= 0 and < 4, DealerTenpai: null } =>
                result.Winner == dealer && rules.RepeatWin == true,
            { Kind: "abort", Winner: null, DealerTenpai: null } => rules.RepeatAbort,
            { Kind: "draw", Winner: null } => rules.RepeatDraw == "tenpai"
                ? result.DealerTenpai : rules.RepeatDraw == "always",
            _ => null
        };
        if (repeat == null || result == null) return new("unknown", "outcome");
        var scores = state.Scores.Select(s => s!.Value).ToArray();
        if (result.Winner is int winner)
        {
            scores[winner] += sticks * 1000;
            sticks = 0;
        }
        var ranking = rules.TieOrder!.Value.OrderByDescending(i => scores[i]).ToImmutableArray();
        int leader = ranking[0];
        bool reached = scores[leader] >= rules.Target;
        bool stop = result.Kind == "win" && rules.WinStop == true || result.Kind == "draw" && rules.DrawStop == true;
        string? end = offset switch
        {
            _ when rules.Bust == "negative" && scores.Min() < 0 ||
                   rules.Bust == "nonpositive" && scores.Min() <= 0 => "bust",
            < 0 => null,
            > 0 when offset == rules.ExtraRounds && rules.HardCap == true => "extension_limit",
            0 when repeat.Value && stop && reached && leader == dealer => "dealer_stop",
            > 0 when repeat.Value && rules.SuddenDeath == true && reached => "target",
            _ when repeat.Value => null,
            _ when reached => "target",
            _ when offset == rules.ExtraRounds => offset == 0 ? "no_extension" : "extension_limit",
            _ => null
        };
        if (end != null)
        {
            if (rules.FinalPot == "leader")
            {
                scores[leader] += sticks * 1000;
                sticks = 0;
            }
            return new("end", end, [.. scores], sticks, ranking);
        }
        int next = repeat.Value ? index : index + 1;
        return new(repeat.Value ? "repeat" : next > last ? "extend" : "advance", result.Kind,
            [.. scores], sticks, ranking, new(Winds[next / 4].ToString(), next % 4 + 1,
                repeat.Value ? dealer : (dealer + 1) % 4, repeat.Value || result.Kind != "win" ? honba + 1 : 0));
    }
}
