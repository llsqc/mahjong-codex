using System.Collections.Immutable;
using MahjongCodex.Domain;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Scoring;

public sealed record Inspection(LegalActions Legal, ImmutableArray<string>? Waits, bool? RiverFuriten, PassedWin Passed);

public sealed partial class Rules
{
    private static bool ValidWindow(State s, ActionWindow w)
    {
        if (w.Phase is "draw" or "after_call")
        {
            if (s.EffectiveCount != 14 || w.Target != null || w.Tile != null) return false;
            return w.Phase == "draw" ? s.Draw != null :
                s.Draw == null && s.Melds[s.Self].LastOrDefault()?.Kind is "chi" or "pon";
        }
        if (s.EffectiveCount != 13 || w.Target is not int target || target is < 0 or > 3 ||
            target == s.Self || w.Tile == null) return false;
        if (w.Phase == "discard")
            return s.Discards[target].LastOrDefault() is { CalledBy: null } d && d.Tile == w.Tile;
        var g = s.Melds[target].LastOrDefault();
        return g?.Kind == w.Phase && (w.Phase == "ankan" && g!.Consumed.Contains(w.Tile) ||
            w.Phase == "kakan" && g!.Tile == w.Tile);
    }

    public LegalActions Enumerate(State state, ActionWindow window, ImmutableArray<Event> prefix)
    {
        var events = Infer(state, prefix, window.Phase == "draw");
        if (!prefix.IsDefaultOrEmpty && !Current(state, window, prefix[^1]))
            return new([], false, ["hand_or_window"]);
        if (!prefix.IsDefault && prefix.IsEmpty && window.Phase is "ankan" or "kakan")
            events = new(KanWin: true);
        return InspectCore(state, window, null, events, prefix).Legal;
    }

    public Inspection Inspect(State state, ActionWindow window, PassedWin passed, WinEvents? events) =>
        InspectCore(state, window, passed, events, []);

    // Practice only: derive choices from a tracked prefix. Never treat them as observed buttons.
    public (Inspection Result, WinEvents Scoring) DerivePractice(State state, ActionWindow window,
        PassedWin passed, ImmutableArray<Event> prefix)
    {
        if (prefix.IsDefaultOrEmpty || window.Buttons.IsDefault || !window.Buttons.IsEmpty ||
            !Current(state, window, prefix[^1]) ||
            passed == PassedWin.Unknown || !Enum.IsDefined(passed))
            return (new(new([], false, ["practice_context"]), null, null, PassedWin.Unknown), new());
        var scoring = Infer(state, prefix, window.Phase == "draw");
        return (InspectCore(state, window, passed, scoring, prefix, derive: true), scoring);
    }

    private Inspection InspectCore(State s, ActionWindow w, PassedWin? verified, WinEvents? events,
        ImmutableArray<Event> prefix, bool derive = false)
    {
        static Inspection Reject(string reason) => new(new([], false, [reason]), null, null, PassedWin.Unknown);
        if (string.IsNullOrEmpty(room.Profile) || room.Profile != s.RuleProfile ||
            room.Kuikae is not ("strict" or "same" or "off") || room.RiichiKan is not ("off" or "waits") ||
            room.RiichiMinRemaining is < 0 or > 70 || room.RiichiMinScore < 0) return Reject("rules");
        if (s.Hand.Contains(null) || !ValidWindow(s, w)) return Reject("hand_or_window");
        if (s.Riichi?[s.Self] is not bool locked) return Reject("riichi");
        var groups = s.Melds[s.Self];
        if (locked && groups.Any(g => g.Kind != "ankan")) return Reject("open_riichi");
        int kans = s.Melds.SelectMany(row => row).Count(g => g.Kind is "ankan" or "daiminkan" or "kakan");
        if (kans > 4) return Reject("kan_limit");
        HashSet<string> reasons = [];
        if (s.HistoryComplete != true) reasons.Add("history");
        if (s.Remaining == null) reasons.Add("remaining");
        bool kan = s.Remaining > 0 && kans < 4;
        bool reaction = w.Phase is not ("draw" or "after_call");
        List<Choice> moves = [];
        Choice? win = null;
        HashSet<string>? waits = null;
        bool? river = null;
        var passed = verified ?? PassedWin.Unknown;
        var hand = s.Hand.Cast<Tile>().ToImmutableArray();
        if (reaction)
        {
            waits = Waits(hand, groups.Length, groups.SelectMany(Shapes.Physical));
            river = s.Discards[s.Self].Any(d => waits.Contains(d.Tile.Base));
            if (river == false && s.HistoryComplete != true) river = null;
            passed = verified ?? Passed(s, prefix, waits);
            if (!Enum.IsDefined(passed) || passed == PassedWin.Unknown) reasons.Add("passed_unknown");
            if (passed == PassedWin.Riichi && !locked || passed == PassedWin.Temporary && locked)
                reasons.Add("passed_conflict");
            if (waits.Contains(w.Tile!.Base) && river == false && passed == PassedWin.Clear &&
                (w.Phase != "ankan" || math.Calculate(hand.Add(w.Tile), groups.Length).Kokushi == -1))
                win = new("ron", w.Tile, w.Target);
            if (w.Phase == "discard" && s.Remaining > 0 && !locked) moves.AddRange(Calls(hand, w, s.Self, kan));
        }
        else
        {
            moves.AddRange(Discards(s, hand, locked, reasons));
            if (w.Phase == "draw")
            {
                if (kan) moves.AddRange(Kans(s, hand, locked));
                if (math.Calculate(s).Minimum == -1) win = new("tsumo", s.Draw, s.Self);
            }
        }
        if (win != null)
        {
            bool? ok = events == null || reaction && events.KanWin != (w.Phase is "ankan" or "kakan")
                ? null : HasYaku(s, win.Build(win.Kind), events);
            if (ok == true) moves.Add(win);
            else if (ok == null) reasons.Add("win_unknown");
        }

        var expected = moves.Select(m => m.Kind).Where(k => k != "discard").ToHashSet();
        var buttons = w.Buttons.IsDefault ? [] : w.Buttons.ToHashSet();
        bool uncertain = reaction && reasons.Contains("win_unknown") && buttons.Contains("ron");
        if ((expected.Count > 0 || uncertain) && (reaction || buttons.Contains("pass")))
        {
            expected.Add("pass");
            moves.Add(new("pass"));
        }
        if (!derive && (w.Buttons.IsDefault || !expected.SetEquals(buttons))) reasons.Add("buttons");
        var actions = ImmutableArray.CreateBuilder<Action>();
        foreach (var move in moves.Where(m => derive || m.Kind == "discard" || buttons.Contains(m.Kind)))
        {
            var action = move.Build($"a{actions.Count}");
            s.ValidateAction(action);
            actions.Add(action);
        }
        if (actions.Count == 0) reasons.Add("no_decision");
        return new(new(actions.ToImmutable(), reasons.Count == 0, [.. reasons.Order(StringComparer.Ordinal)]),
            waits?.Order(StringComparer.Ordinal).ToImmutableArray(), river, passed);
    }
}
