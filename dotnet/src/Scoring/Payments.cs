using System.Collections.Immutable;
using MahjongCodex.Domain;
using Action = MahjongCodex.Domain.Action;
using static MahjongCodex.Scoring.Shapes;

namespace MahjongCodex.Scoring;

public sealed record WinEvents(bool? Riichi = null, bool DoubleRiichi = false, bool Ippatsu = false,
    bool Last = false, bool KanWin = false, bool FirstDraw = false);

public sealed record Settlement(Score Score, ImmutableArray<Yaku> Yaku, int Dora, int Red, int Ura,
    int Basic, int Pot);

public sealed partial class Rules
{
    private static int Basic(int han, int fu, int limits) => limits > 0 ? 8000 * limits : han switch
    {
        >= 13 => 8000, >= 11 => 6000, >= 8 => 4000, >= 6 => 3000, >= 5 => 2000,
        _ => Math.Min(2000, fu << (han + 2))
    };

    private static ImmutableArray<int> Payments(State s, Action action, int basic)
    {
        int[] deltas = new int[4];
        bool ron = action.Kind == "ron";
        for (int i = 0; i < 4; i++)
        {
            if (i == s.Self || ron && i != action.Move.Target) continue;
            int factor = ron ? (s.Self == s.Dealer ? 6 : 4) : (s.Dealer == i || s.Dealer == s.Self ? 2 : 1);
            int amount = (basic * factor + 99) / 100 * 100 + (ron ? 300 : 100) * s.Honba!.Value;
            deltas[i] -= amount;
            deltas[s.Self] += amount;
        }
        return [.. deltas];
    }

    private static int Next(int i) => i switch { 8 => 0, 17 => 9, 26 => 18, 30 => 27, 33 => 31, _ => i + 1 };

    public Score? Evaluate(State state, Action win, ImmutableArray<Event> prefix)
    {
        var events = Infer(state, prefix, win.Kind == "tsumo");
        try { return Settle(state, win, events)?.Score; }
        catch (ContractException) { return null; }
    }

    public static bool? HasYaku(State state, Action action, WinEvents events)
    {
        try { return Candidates(state, action, events, false, []).Any(); }
        catch (ContractException) { return null; }
    }

    public static Settlement? Settle(State state, Action action, WinEvents events, params Tile[] ura) =>
        Candidates(state, action, events, true, ura).MaxBy(x =>
            (x.Score.Deltas[state.Self], x.Score.Yakuman, x.Score.Han, x.Score.Fu));

    private static void Require(bool valid, string code)
    {
        if (!valid) throw new ContractException(code);
    }

    private static IEnumerable<Settlement> Candidates(State s, Action action, WinEvents events, bool settle, Tile[] ura)
    {
        s.ValidateAction(action);
        Require(action.Kind is "ron" or "tsumo", "win_action");
        bool tsumo = action.Kind == "tsumo";
        var tile = tsumo ? s.Draw : action.Move.Tile;
        Require(tile != null && !s.Hand.Contains(null), "unknown_hand");
        Require(s.Dealer != null && s.RoundWind != null, "unknown_wind");
        int seat = 27 + (s.Self - s.Dealer!.Value + 4) % 4;
        int wind = 27 + "ESWN".IndexOf(s.RoundWind!, StringComparison.Ordinal);
        var melds = s.Melds[s.Self];
        var groups = melds.Select(Fixed).ToArray();
        bool closed = groups.All(g => !g.Open);
        bool? declared = s.Riichi?[s.Self];
        bool ready = events.Riichi ?? (closed ? declared : false) ?? throw new ContractException("unknown_events");
        events = events with { Riichi = ready };
        Require(declared == null || declared == ready, "riichi_conflict");
        Require(!ready || closed, "open_riichi");
        Require(ready || !(events.Ippatsu || events.DoubleRiichi), "riichi_required");
        Require(!events.FirstDraw || tsumo && !s.Melds.Any(row => row.Length > 0) && !ready &&
            s.Discards[s.Self].IsEmpty && (seat != 27 || s.Discards.All(row => row.IsEmpty)) &&
            !events.Last && !events.KanWin, "first_draw");
        Require(!events.KanWin || !events.Last && (!tsumo || groups.Any(g => g.Kan) && !events.Ippatsu), "kan_win");

        var hand = s.Hand.Cast<Tile>().ToList();
        if (!tsumo) hand.Add(tile!);
        var physical = hand.Concat(melds.SelectMany(Physical)).ToArray();
        var indicators = s.DoraIndicators;
        if (settle)
        {
            Require(s.Honba != null && s.Sticks != null, "unknown_payment");
            Require(!indicators.IsEmpty && !indicators.Contains(null), "unknown_dora");
            Require(ura.All(t => t != null), "unknown_ura");
            Require(ura.Length == (ready ? indicators.Length : 0), "ura_count");
        }
        int[] counts = new int[34];
        foreach (var t in physical) counts[Index(t)]++;
        var known = (int[])counts.Clone();
        foreach (var t in indicators.OfType<Tile>().Concat(ura)) known[Index(t)]++;
        Require(known.Max() <= 4, "tile_count");

        int win = Index(tile!);
        foreach (var shape in All(hand, groups, win, tsumo))
        {
            var (items, fu, limits) = Patterns.Count(shape, counts, win, closed, tsumo, seat, wind, events);
            if (items.Count == 0) continue;
            int dora = 0, red = 0, hidden = 0, han = 0;
            if (settle && limits == 0)
            {
                dora = indicators.Sum(t => counts[Next(Index(t!))]);
                red = physical.Count(t => t.Code[0] == '0');
                hidden = ura.Sum(t => counts[Next(Index(t))]);
                han = items.Sum(y => y.Value) + dora + red + hidden;
            }
            int basic = Basic(han, fu, limits);
            yield return new(new(han, fu, limits, settle ? Payments(s, action, basic) : []),
                [.. items], dora, red, hidden, basic, (s.Sticks ?? 0) * 1000);
        }
    }
}
