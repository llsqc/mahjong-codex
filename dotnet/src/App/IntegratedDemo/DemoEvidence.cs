using System.Collections.Immutable;
using MahjongCodex.App.Demo;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;
using MahjongCodex.Strategy;
using MahjongCodex.Tiles;
using GameAction = MahjongCodex.Domain.Action;
using Seat = MahjongCodex.Desktop.Presentation.Opponent;

namespace MahjongCodex.App.IntegratedDemo;

internal sealed record DemoEvidence(HistoryEntry Entry, LegalActions? Legal,
    GameAction? Akagi, GameAction? Codex)
{
    public static string? Label(GameAction? action) =>
        action is { Kind: "discard", Move.Tile: { } tile, Move.Tsumogiri: bool draw }
            ? (draw ? "摸切" : "手切") + TileLabel.Describe(tile).Name : null;

    // ReplayIndex retains only self draw / after-call windows with no special buttons.
    // Recheck the same window without treating a subsequent played move as advice.
    public static DemoEvidence Read(DemoTurn turn, Rules rules)
    {
        var entry = turn.Entry with { Recommended = null, Origin = null, Evidence = null, Reason = null };
        if (entry.Position is not { EffectiveCount: 14 } state) return new(entry, null, null, null);
        var legal = rules.Inspect(state, new(state.Draw == null ? "after_call" : "draw", null, null, []),
            PassedWin.Unknown, null).Legal;
        if (!legal.Complete) return new(entry, null, null, null);

        var notes = turn.Notes.IsDefault ? [] : turn.Notes
            .Where(n => n.Seq == turn.Seq && n.Kind == "decision").Take(2).ToArray();
        if (notes.Length != 1) return new(entry, legal, null, null);
        var note = notes[0];
        GameAction? Match(string? text) => !string.IsNullOrWhiteSpace(text) &&
            legal.Actions.Where(a => Label(a) == text).Take(2).ToArray() is [var unique] ? unique : null;

        var akagi = Match(note.Akagi);
        var codex = Match(note.Codex);
        // The free text may mention both moves. Suppress it if either fails validation.
        var reason = akagi != null && codex != null ? note.Text : null;
        return new(entry with { Recommended = codex, Origin = codex == null ? null : AdviceSource.Offline,
            Reason = reason }, legal, akagi, codex);
    }

    public DisplayTurn? Project(DecisionKey key, TimeSpan now)
    {
        if (Legal == null || Entry.Position is not { } state) return null;
        var shapes = new TileMath().ForDiscards(state, Legal.Actions);
        var facts = Defense.Facts(state, Legal.Actions, []);
        CandidateEvidence Row(GameAction action)
        {
            SeatRisk Risk(Seat seat, int offset)
            {
                int actor = (state.Self + offset) % 4;
                string id = $"{actor}.{action.Id}";
                var estimate = facts["risk.estimate." + id].Text;
                var level = estimate.Split('（')[0] switch
                {
                    "放铳危险度现物" => "现物", "放铳危险度高" => "高危",
                    "放铳危险度中" => "中危", "放铳危险度低" => "低危", _ => "未知"
                };
                return new(seat, level, state.Riichi?[actor],
                    facts["defense." + id].Text, facts["risk.estimate." + id].Text);
            }
            if (!shapes.TryGetValue(action.Id, out var shape)) return new(action);
            return new(action, shape.Shanten.Minimum, shape.Improvements.Sum(i => i.Unseen),
                [.. shape.Improvements.Select(i => new Improvement(i.Tile, i.Unseen))],
                [Risk(Seat.Upper, 3), Risk(Seat.Across, 2), Risk(Seat.Lower, 1)]);
        }
        Suggestion? Simulated(GameAction? action) => action == null ? null :
            new(key, action, AdviceSource.Offline, now, Entry.Reason);
        var primary = Simulated(Codex);
        return new(key, TimeSpan.MaxValue, Legal, true, primary, primary, Simulated(Akagi),
            [.. Legal.Actions.Select(Row)], ChoiceReason: Entry.Reason);
    }
}
