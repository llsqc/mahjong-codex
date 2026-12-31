using System.Collections.Immutable;
using MahjongCodex.Domain;

namespace MahjongCodex.Scoring;

public enum PassedWin { Unknown, Clear, Temporary, Riichi }

public static class Furiten
{
    public static PassedWin Decline(this PassedWin prior, bool? missed, bool? riichi)
    {
        if (prior == PassedWin.Riichi || missed == false) return prior;
        if (missed == null || riichi == null) return PassedWin.Unknown;
        return riichi.Value ? PassedWin.Riichi : PassedWin.Temporary;
    }

    public static PassedWin OwnDraw(this PassedWin prior, bool? riichi) =>
        prior == PassedWin.Riichi || prior == PassedWin.Unknown && riichi != false ? prior : PassedWin.Clear;
}

public sealed partial class Rules
{
    private static bool IsMeld(Event e) => e.Kind is "chi" or "pon" or "ankan" or "kakan" or "daiminkan";

    // Empty prefix denotes a standalone snapshot. Explicit event facts can be supplied to Settle/Inspect.
    private static WinEvents Infer(State state, ImmutableArray<Event> prefix, bool tsumo)
    {
        if (prefix.IsDefaultOrEmpty) return new(Last: state.Remaining == 0);
        Event.Prefix(prefix, state.Self);
        var events = prefix.Where(e => e.Kind is not ("pass" or "ron" or "tsumo")).ToArray();
        int declaration = Array.FindLastIndex(events, e => e.Actor == state.Self && e.Kind == "riichi");
        bool replacement = tsumo && events.Length >= 2 && events[^1].Kind == "draw" &&
            events[^2].Actor == state.Self && events[^2].Kind is "kakan" or "ankan" or "daiminkan";
        bool kan = replacement || !tsumo && events.LastOrDefault()?.Kind is "ankan" or "kakan";
        bool first = tsumo && state.HistoryComplete == true && events.LastOrDefault()?.Kind == "draw" &&
            state.Melds.All(row => row.IsEmpty) && state.Discards[state.Self].IsEmpty;
        bool early = declaration >= 0 && !events.Take(declaration).Any(e =>
            IsMeld(e) || e.Actor == state.Self && e.Kind == "discard");
        bool oneShot = declaration >= 0 && !events.Skip(declaration + 1).Any(e =>
            IsMeld(e) || e.Actor == state.Self && e.Kind == "discard");
        return new(DoubleRiichi: early, Ippatsu: oneShot, Last: !kan && state.Remaining == 0,
            KanWin: kan, FirstDraw: first);
    }

    private static bool Current(State s, ActionWindow window, Event e)
    {
        if (window.Phase == "draw") return e.Actor == s.Self && e.Kind == "draw" && e.Draw == s.Draw;
        if (window.Phase == "after_call")
        {
            var latest = s.Melds[s.Self].LastOrDefault();
            return e.Actor == s.Self && e.Kind is "chi" or "pon" && latest?.Kind == e.Kind &&
                latest.Tile == e.Move!.Tile && latest.Target == e.Move.Target &&
                latest.Consumed.OrderBy(t => t.Code, StringComparer.Ordinal)
                    .SequenceEqual(e.Move.Consumed.OrderBy(t => t.Code, StringComparer.Ordinal));
        }
        if (e.Actor != window.Target) return false;
        return window.Phase switch
        {
            "discard" => e.Kind is "discard" or "riichi" && e.Move!.Tile == window.Tile,
            "kakan" => e.Kind == "kakan" && e.Move!.Tile == window.Tile,
            "ankan" => e.Kind == "ankan" && window.Tile != null && e.Move!.Consumed.Contains(window.Tile),
            _ => false
        };
    }

    // Only compare waits over a stable hand. A call can change the old waits before the next draw.
    private static PassedWin Passed(State state, ImmutableArray<Event> prefix, HashSet<string> waits)
    {
        if (prefix.IsDefault || state.HistoryComplete != true) return PassedWin.Unknown;
        bool locked = state.Riichi?[state.Self] == true;
        for (int i = prefix.Length - 2; i >= 0; i--)
        {
            var e = prefix[i];
            if (e.Actor == state.Self)
            {
                if (e.Kind == "riichi" || e.Kind == "draw" && !locked) return PassedWin.Clear;
                if (IsMeld(e)) return PassedWin.Unknown;
            }
            else if (e.Kind is "discard" or "riichi" or "kakan" && waits.Contains(e.Move!.Tile!.Base))
                return PassedWin.Clear.Decline(true, locked);
            else if (e.Kind == "ankan" && waits.Contains(e.Move!.Consumed[0].Base))
                return PassedWin.Unknown;
        }
        return PassedWin.Clear;
    }
}
