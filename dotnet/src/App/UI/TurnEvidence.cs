using System.Collections.Immutable;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Strategy;
using Seat = MahjongCodex.Desktop.Presentation.Opponent;

namespace MahjongCodex.App.UI;

internal static class TurnEvidence
{
    public static ImmutableArray<CandidateEvidence> Candidates(TableSnapshot view, IClock clock,
        CancellationToken token)
    {
        var search = new Search(clock, capacity: 0).Analyze(view, view.Deadline, token);
        var shapes = search.Status == "complete"
            ? search.Projections.ToDictionary(p => p.ActionId, p => p.Current) : [];

        return Rows(view,token,action=>shapes.TryGetValue(action.Id,out var shape)
            ? new(action,shape.Shanten,shape.Unseen,[.. shape.Improvements.Select(i=>new Improvement(new(i.Base),i.Unseen))])
            : new(action));
    }

    // The live UI needs only the immediate discard shape, not a two-draw search.
    public static ImmutableArray<CandidateEvidence> Immediate(TableSnapshot view,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var shapes=new MahjongCodex.Tiles.TileMath().ForDiscards(view.State!,view.Legal!.Actions);
        return Rows(view,token,action=>shapes.TryGetValue(action.Id,out var shape)
            ? new(action,shape.Shanten.Minimum,shape.Improvements.Sum(i=>i.Unseen),
                [.. shape.Improvements.Select(i=>new Improvement(i.Tile,i.Unseen))])
            : new(action));
    }

    static ImmutableArray<CandidateEvidence> Rows(TableSnapshot view,CancellationToken token,
        Func<MahjongCodex.Domain.Action,CandidateEvidence> describe)
    {
        var state=view.State!;
        var actions=view.Legal!.Actions;
        var facts=Defense.Facts(state,actions,view.PrefixComplete ? view.Prefix : [],token);
        return [.. actions.Select(action =>
        {
            SeatRisk Risk(Seat seat, int offset)
            {
                int actor = (state.Self + offset) % 4;
                string? Read(string name, string precision = "exact") =>
                    facts.TryGetValue($"{name}.{actor}.{action.Id}", out var f) &&
                    f.Actor == actor && f.ActionId == action.Id && f.Precision == precision ? f.Text : null;
                var estimate = Read("risk.estimate", "estimate");
                var level = estimate?.Split('（')[0] switch
                {
                    "放铳危险度现物" => "现物", "放铳危险度高" => "高危",
                    "放铳危险度中" => "中危", "放铳危险度低" => "低危", _ => "未知"
                };
                return new(seat, level, state.Riichi?[actor], Read("defense"), estimate);
            }

            return describe(action) with { Risks=action.Kind is "discard" or "riichi"
                    ? [Risk(Seat.Upper, 3), Risk(Seat.Across, 2), Risk(Seat.Lower, 1)] : null };
        })];
    }

    // Check both before dispatch and after the same shell port accepted the result.
    public static DisplayTurn Accept(DisplayTurn turn, TableSnapshot view, Advice advice,
        TimeSpan seen, IClock clock, CancellationToken token)
    {
        var now = clock.Now;
        if (advice.Elapsed < TimeSpan.Zero || !Enum.IsDefined(advice.Source) ||
            string.IsNullOrWhiteSpace(advice.Reason) || advice.Source != AdviceSource.Offline && advice.Reference == null ||
            advice.Key != turn.Key || !view.IsCurrent(turn.Key, clock, token) ||
            !turn.Allows(advice.Action) || now < seen || advice.Elapsed > now - seen) return turn;
        var cutoff = turn.Deadline;
        if (advice.Source == AdviceSource.Cloud && cutoff - seen >= TimeSpan.FromSeconds(3))
            cutoff -= TimeSpan.FromMilliseconds(1500);
        if (now >= cutoff) return turn;

        Suggestion? akagi = null;
        if (advice.Reference is { } reference)
        {
            if (!view.Accepts(reference, clock, token)) return turn;
            var first = turn.Legal.Actions.Single(a => a.Id == reference.Value.Ranked[0]);
            if (advice.Source == AdviceSource.Akagi && first.Id != advice.Action.Id) return turn;
            akagi = new(turn.Key, first, AdviceSource.Akagi, now, Reference: reference.Source);
        }
        var primary = new Suggestion(turn.Key, advice.Action, advice.Source, now,
            advice.Reason, advice.Reference?.Source);
        return turn with
        {
            Primary = primary, Codex = advice.Source == AdviceSource.Cloud ? primary : null,
            Akagi = advice.Source == AdviceSource.Akagi ? primary : akagi,
            VerificationDeadline = cutoff, ChoiceReason = advice.Reason
        };
    }
}
