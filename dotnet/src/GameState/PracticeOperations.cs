using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.GameState;

public sealed partial class Tracker
{
    public bool PracticeOperations { get; init; }
    public bool ConfirmKanDraw { get; init; }
    TimeSpan? pendingIndicator;


    // Internal evidence survives intervening markers, never the public live decision.
    private LegalActions? pendingChoices;
    private bool pendingWait;

    private LegalActions? PracticeDecision(State state, string kind, bool live)
    {
        ActionWindow window;
        bool robbery = kind is "kakan" or "ankan";
        if (turn == self && kind is "tsumo" or "chi" or "pon")
            window = new(kind == "tsumo" ? "draw" : "after_call", null, null, []);
        else if (turn != self && (kind == "dahai" || robbery))
        {
            var move = Prefix!.Events[^1].Move!;
            window = new(robbery ? kind : "discard", turn, move.Tile ?? move.Consumed[0], []);
        }
        else return null;

        // A kan can be robbed before its indicator is turned. No other missing indicators
        // are trusted. A draw after a kan with a delayed indicator stays unpublished.
        bool known = state.Scores.All(v => v >= 0) &&
            (CurrentDora || robbery && state.DoraIndicators.Length == kans);
        var (inspection, scoring) = Web.DerivePractice(state, window, passed, Prefix!.Events);
        var legal = inspection.Legal;
        if (window.Phase == "discard")
        {
            // As in Rules.Passed, a missed wait includes a structural wait without yaku.
            pendingWait = inspection.Waits?.Contains(window.Tile!.Base) == true;
        }
        else if (robbery) pendingWait = legal.Actions.Any(a => a.Kind == "ron");

        if (legal.Complete || legal.Reasons is ["no_decision"]) pendingChoices = legal;
        if (!known || !live || !legal.Complete || legal.Actions.IsEmpty) return null;
        // Nine terminals is not representable in the action contract. Don't publish a subset.
        if (scoring.FirstDraw && state.Hand.Cast<Tile>()
            .Where(t => t.Code[1] == 'z' || t.Code[0] is '1' or '9').Distinct().Count() >= 9)
            return null;

        Context = new(new(session, Prefix.DecisionId), Prefix, window, passed, scoring, Memory!);
        return legal;
    }

    private void ResolveOperation(Event item, JsonObject payload)
    {
        if (item.Actor == self && item.Move != null && pendingChoices != null)
        {
            var signature = payload.DeepClone().AsObject();
            signature["kind"] = item.Kind;
            Action.MatchSignature(signature.ToJsonString(), pendingChoices.Actions);
        }

        // A second winner can still claim the same discard. Only a subsequent non-win
        // event establishes that play has moved past this response opportunity.
        if (item.Kind == "ron") return;
        if (pendingWait) passed = passed.Decline(true, Locked(self));
        pendingWait = false;
        pendingChoices = null;
    }
}
