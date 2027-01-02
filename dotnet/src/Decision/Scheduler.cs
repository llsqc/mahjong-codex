using System.Runtime.CompilerServices;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Scoring;
using MahjongCodex.Strategy;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Decision;

public sealed record Opportunity(ActionWindow Window, TimeSpan Seen, TimeSpan? GameDeadline = null,
    string Style = "balanced", Endgame? Goal = null, DecisionContext? Context = null);

/// <summary>One ordered table session. The caller owns the adapters and cancels on loss of focus or sync.</summary>
public sealed class Scheduler(TableSession session, IClock clock, TimeProvider timers,
    ICodexClient? client = null, ILocalWorker? worker = null, IRules? rules = null, ISearch? search = null,
    Func<Exception, AdapterFailure>? classify = null) : IDecision, IDisposable
{
    private sealed record Limit(TimeSpan At);
    private static readonly ConditionalWeakTable<Request, Limit> Limits = new();
    public static TimeSpan DeadlineFor(Request request) => Limits.TryGetValue(request, out var limit)
        ? limit.At : throw new ContractException("unbound_request");

    private readonly IRules legality = rules ?? new Rules();
    private readonly ISearch ranking = search ?? new Search(clock);
    private readonly object gate = new();
    private readonly HashSet<string> consumed = [];
    private long sequence = -1;
    private CancellationTokenSource? active;
    private bool closed;

    public ValueTask<Advice?> DecideAsync(TableSnapshot turn, BoundReference? reference, CancellationToken cancellationToken)
    {
        // Tracker supplies a five-second TTL, not the game's operation deadline.
        var seen = Later(TimeSpan.Zero, turn.Deadline - TimeSpan.FromSeconds(5));
        return DecideAsync(turn, reference, new(new(turn.State?.Draw == null ? "after_call" : "draw",
            null, null, []), seen), cancellationToken);
    }

    public ValueTask<Advice?> DecideAsync(TableSnapshot turn, BoundReference? reference,
        Opportunity opportunity, CancellationToken cancellationToken = default) =>
        DecideCoreAsync(turn, reference, opportunity, cancellationToken, null);

    /// <summary>Only for review of a captured practice decision. The owner must cancel at its
    /// discard boundary and independently revalidate before using an answer as live advice.</summary>
    public ValueTask<Advice?> AnalyzePracticeAsync(TableSnapshot turn, BoundReference reference,
        DecisionContext context, CancellationToken token)
    {
        if (!token.CanBeCanceled || client == null || !turn.Accepts(reference, clock, token))
            return ValueTask.FromResult<Advice?>(null);
        // An action-bound practice snapshot has no wall-clock origin. Start its resource
        // budget when the reference is submitted, never by subtracting from MaxValue.
        var seen = turn.Deadline == TimeSpan.MaxValue ? clock.Now :
            Later(TimeSpan.Zero, turn.Deadline - TimeSpan.FromSeconds(5));
        var opportunity = new Opportunity(context.Window, seen, Context: context);
        return DecideCoreAsync(turn, reference, opportunity, token, null, review: true);
    }

    /// <summary>Submit once after matching ends. Missing and ambiguous references are terminal.</summary>
    public async ValueTask<BudgetResult> DecideBudgetedAsync(ResponseBudget budget,
        IReadOnlyList<BoundReference> matches, CancellationToken cancellationToken = default)
    {
        var turn = budget.Turn;
        var reference = matches.Count == 1 ? matches[0] : null;
        var rejection = cancellationToken.IsCancellationRequested ? "cancelled" :
            turn.Legal is not { Complete: true, Actions.Length: >= 2 } ? "no_legal_choice" :
            clock.Now >= budget.PresentationDeadline ? "expired" :
            matches.Count == 0 ? "missing_reference" :
            matches.Count > 1 ? "ambiguous_reference" :
            reference?.Value == null || !turn.Accepts(reference, clock, cancellationToken) ? "invalid_reference" :
            budget.Remaining(clock) == TimeSpan.Zero ? "late_reference" : null;
        var advice = await DecideCoreAsync(turn, reference, budget.Opportunity, cancellationToken,
            budget, rejection != null).ConfigureAwait(false);
        if (advice != null) return new(advice, advice.FallbackReason ?? advice.Source.ToString().ToLowerInvariant());
        if (cancellationToken.IsCancellationRequested) return new(null, "cancelled");
        return new(null, rejection ?? (clock.Now >= budget.PresentationDeadline ? "expired" :
            clock.Now >= budget.Cutoff ? "timeout" : "rejected"));
    }

    private async ValueTask<Advice?> DecideCoreAsync(TableSnapshot turn, BoundReference? reference,
        Opportunity opportunity, CancellationToken cancellationToken, ResponseBudget? budget, bool rejected = false, bool review = false)
    {
        if (turn.Session != session || budget == null && cancellationToken.IsCancellationRequested) return null;
        var start = opportunity.Seen;
        if (start < TimeSpan.Zero || start > clock.Now || start > TimeSpan.MaxValue - TimeSpan.FromSeconds(5))
            return null;
        var game = opportunity.GameDeadline ?? TimeSpan.MaxValue;
        if (game < TimeSpan.Zero) return null;
        bool actionBound = review && turn.Deadline == TimeSpan.MaxValue;
        if (review && start > TimeSpan.MaxValue - TimeSpan.FromHours(2)) return null;
        var end = actionBound ? start + TimeSpan.FromHours(2) :
            budget?.PresentationDeadline ?? Earlier(game, Earlier(turn.Deadline, start + TimeSpan.FromSeconds(5)));
        bool shortTime = budget?.ShortTime ?? game - start < TimeSpan.FromSeconds(3);
        var cutoff = actionBound ? end : budget?.Cutoff ?? (shortTime ? end : Earlier(end, Earlier(start + TimeSpan.FromMilliseconds(4500),
            game - TimeSpan.FromMilliseconds(1500))));
        CancellationTokenSource? old;
        CancellationTokenSource run;
        lock (gate)
        {
            if (closed || turn.Sequence <= sequence) return null;
            sequence = turn.Sequence;
            old = active;
            active = run = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        }
        Stop(old);
        var token = run.Token;
        bool detached = false;
        try
        {
            if (turn.Key is not { } key || clock.Now >= end ||
                !turn.IsCurrent(key, clock, token) || turn.Legal!.Actions.Length < 2 ||
                !turn.PrefixComplete || turn.Prefix.IsEmpty || !turn.Legal.Reasons.IsDefaultOrEmpty) return null;
            lock (gate)
                if (active != run || !consumed.Add(key.DecisionId)) return null;

            if (rejected) return null;
            if (opportunity.Context is { } context && !Matches(turn, context, opportunity.Window)) return null;
            // Validate event/river consistency even when already past the cloud cutoff.
            Defense.Opponents(turn.State!, turn.Prefix);
            var actions = turn.Legal.Actions;
            var legal = legality.Enumerate(turn.State!, opportunity.Window, turn.Prefix);
            if (!legal.Complete || !legal.Reasons.IsDefaultOrEmpty || legal.Actions.Length != actions.Length ||
                !legal.Actions.Zip(actions).All(pair => Same(pair.First, pair.Second))) return null;

            Advice? Finish(Action action, AdviceSource source, string reason, string? failure = null)
            {
                lock (gate)
                {
                    if (active != run || !turn.IsCurrent(key, clock, token) ||
                        reference != null && !turn.Accepts(reference, clock, token)) return null;
                    var now = clock.Now;
                    if (now < start || now >= end || now >= cutoff &&
                        (source == AdviceSource.Cloud || budget != null && source == AdviceSource.Offline)) return null;
                    return new(key, action, source, reason, now - start, reference, FallbackReason: failure);
                }
            }

            if (client == null)
            {
                reference = null;
                var localLimit = budget?.Cutoff ?? end;
                if (clock.Now >= localLimit) return null;
                var ranked = await Wait(Task.Run(() => ranking.Rank(turn, localLimit, token), token), localLimit, token);
                if (budget != null && clock.Now >= localLimit) return null;
                if (ranked.IsDefault || ranked.Length != actions.Length ||
                    ranked.DistinctBy(c => c.Action.Id).Count() != actions.Length ||
                    ranked.Any(c => !actions.Any(a => Same(a, c.Action)))) return null;
                // Search only orders discards. Do not infer a preference between calls.
                var pick = actions.FirstOrDefault(a => a.Kind is "ron" or "tsumo")
                    ?? ranked.FirstOrDefault(c => c.Action.Kind is "discard" or "riichi")?.Action;
                if (pick == null) return null;
                var local = Evidence.Collect(turn, legality, opportunity.Goal, token);
                return Finish(actions.Single(a => a.Id == pick.Id), AdviceSource.Offline, Evidence.Local(pick, local));
            }

            if (reference == null && (session.Source != TableSourceKind.SteamVision || worker == null)) return null;
            if (reference != null && (reference.Value == null || !turn.Accepts(reference, clock, token))) return null;
            Dictionary<string, Fact>? facts = null;
            Advice? Fallback(string code)
            {
                var chosen = actions.Single(a => a.Id == reference!.Value.ActionId);
                return Finish(chosen, AdviceSource.Akagi, Evidence.Local(chosen, facts), code);
            }

            if (budget != null && shortTime) return Fallback("short_time");
            if (clock.Now >= cutoff) return reference == null ? null : Fallback("timeout");
            var computation = Task.Run(() => Evidence.Collect(turn, legality, opportunity.Goal, token), token);
            Observe(computation);
            if (reference == null)
            {
                try { reference = await Wait(worker!.AnalyzeAsync(turn, token).AsTask(), cutoff, token); }
                catch (Exception) { return null; }
                if (reference?.Value == null || !turn.Accepts(reference, clock, token)) return null;
            }
            Request request;
            try
            {
                facts = await Wait(computation, cutoff, token);
                if (budget != null && clock.Now >= cutoff) return Fallback("timeout");
                request = Request.Create(key.DecisionId, turn.State!, actions, facts, reference.Value, opportunity.Style);
                request.ValidateComplete(legal.Actions);
            }
            catch (TimeoutException) { return Fallback("timeout"); }
            catch (ContractException) { return null; }

            try
            {
                lock (gate)
                    if (active != run || !turn.Accepts(reference, clock, token)) return null;
                if (clock.Now >= cutoff) return Fallback("timeout");
                // The caller rotates practice requests on actual discards, not elapsed seconds.
                // The practice host's two-hour session limit also bounds transport resources.
                var receiveUntil = review ? start + TimeSpan.FromHours(2) : cutoff;
                Limits.Add(request, new(receiveUntil));
                var pending = client.AskAsync(request, token).AsTask();
                if (shortTime)
                {
                    var immediate = Fallback("short_time");
                    detached = true;
                    _ = RetireAsync(pending, end, run);
                    return immediate;
                }
                var answer = await Wait(pending, receiveUntil, token);
                if (clock.Now >= receiveUntil) return Fallback("timeout");
                if (answer == null) return Fallback("invalid");
                var verified = Evidence.Check(request, answer, facts);
                var chosen = actions.Single(a => a.Id == verified.ActionId);
                var reason = verified.Reason;
                if (review)
                {
                    lock (gate)
                    {
                        if (active != run || token.IsCancellationRequested || clock.Now >= receiveUntil) return null;
                        return new(key, chosen, AdviceSource.Cloud, reason, clock.Now - start, reference);
                    }
                }
                return Finish(chosen, AdviceSource.Cloud, reason) ?? Fallback("timeout");
            }
            catch (Exception ex)
            {
                var kind = ex switch
                {
                    OperationCanceledException => AdapterFailure.Cancelled,
                    TimeoutException => AdapterFailure.Timeout,
                    ContractException => AdapterFailure.Invalid,
                    _ => classify?.Invoke(ex) ?? AdapterFailure.Unavailable
                };
                return kind == AdapterFailure.Cancelled ? null :
                    Fallback(clock.Now >= cutoff ? "timeout" : kind.ToString().ToLowerInvariant());
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException or ContractException)
        {
            return null;
        }
        finally { if (!detached) Release(run); }
    }

    private static bool Matches(TableSnapshot turn, DecisionContext context, ActionWindow window)
    {
        var prefix = context.Prefix;
        var opening = prefix.Opening;
        var state = turn.State!;
        if (context.Key != turn.Key || prefix.Ended || prefix.DecisionId != turn.Key!.DecisionId ||
            context.Window != window || !prefix.Events.SequenceEqual(turn.Prefix) ||
            opening.Self != state.Self || opening.MatchFormat != state.MatchFormat ||
            opening.RoundWind != state.RoundWind || opening.RoundNumber != state.RoundNumber ||
            opening.Dealer != state.Dealer || opening.Honba != state.Honba ||
            !opening.DoraIndicators.Concat(prefix.Markers.Where(m => m.Kind == "dora").Select(m => m.Tile))
                .SequenceEqual(state.DoraIndicators)) return false;
        if (!prefix.Markers.Any(m => m.Kind == "reach_accepted") &&
            (opening.Sticks != state.Sticks || !opening.Scores.SequenceEqual(state.Scores))) return false;
        if (!turn.Prefix.Any(e => e.Kind is "ankan" or "kakan" or "daiminkan") &&
            state.Remaining != 70 - turn.Prefix.Count(e => e.Kind == "draw")) return false;
        var hand = opening.Hand.ToList();
        foreach (var e in turn.Prefix.Where(e => e.Actor == state.Self))
        {
            if (e.Kind == "draw") hand.Add(e.Draw);
            if (e.Kind is "discard" or "riichi" or "kakan" && !hand.Remove(e.Move!.Tile)) return false;
            if (e.Kind is "chi" or "pon" or "ankan" or "daiminkan")
                foreach (var tile in e.Move!.Consumed)
                    if (!hand.Remove(tile)) return false;
        }
        return hand.OrderBy(t => t?.Code).SequenceEqual(state.Hand.OrderBy(t => t?.Code));
    }

    private static TimeSpan Earlier(TimeSpan a, TimeSpan b) => a < b ? a : b;
    private static TimeSpan Later(TimeSpan a, TimeSpan b) => a > b ? a : b;

    private static bool Same(Action a, Action b) => a.Id == b.Id && a.Kind == b.Kind &&
        a.Move.Tile == b.Move.Tile && a.Move.Target == b.Move.Target && a.Move.Tsumogiri == b.Move.Tsumogiri &&
        a.Move.Consumed.Select(t => t.Code).Order().SequenceEqual(b.Move.Consumed.Select(t => t.Code).Order());

    private static void Observe(Task task) => _ = task.ContinueWith(t => _ = t.Exception,
        CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
        TaskScheduler.Default);

    private Task<T> Wait<T>(Task<T> task, TimeSpan limit, CancellationToken token)
    {
        Observe(task);
        return task.WaitAsync(Later(TimeSpan.Zero, limit - clock.Now), timers, token);
    }

    private async Task RetireAsync(Task<Answer> pending, TimeSpan end, CancellationTokenSource run)
    {
        try { await Wait(pending, end, run.Token); }
        catch (Exception) { /* A short-time reply never becomes a second suggestion. */ }
        finally { Release(run); }
    }

    private static void Stop(CancellationTokenSource? run)
    {
        try { run?.Cancel(); }
        catch (AggregateException) { } // Adapter cancellation callbacks cannot break the next window.
        catch (ObjectDisposedException) { } // Finished between replacement and cancellation.
    }

    private void Release(CancellationTokenSource run)
    {
        lock (gate) { if (active == run) active = null; }
        Stop(run);
        run.Dispose();
    }

    public void Cancel()
    {
        CancellationTokenSource? current;
        lock (gate) { current = active; active = null; }
        Stop(current);
    }

    public void Dispose()
    {
        lock (gate) closed = true;
        Cancel();
    }
}
