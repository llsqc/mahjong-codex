using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.Replay;

public sealed class OfflineReplay(IClock clock, IDecision decision, Diagnostics diagnostics,
    Func<TableSnapshot, BoundReference?>? reference = null) : IReplay
{
    // The caller owns the source. A broken stream ends this run, never resume on a partial prefix.
    public async IAsyncEnumerable<Advice> RunAsync(ITableSource source,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var session = source.Session;
        long previous = -1;
        Pending? pending = null;
        await using var reader = source.ReadAsync(cancellationToken).GetAsyncEnumerator(cancellationToken);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (!await reader.MoveNextAsync()) yield break;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception)
            {
                diagnostics.SourceFailures++;
                throw new ContractException("replay_source");
            }

            var turn = reader.Current;
            if (turn.Session != session || source.Session != session || turn.Sequence <= previous ||
                turn.Sync == SyncStatus.Desynchronized)
            {
                diagnostics.SourceFailures++;
                throw new ContractException("replay_order");
            }
            previous = turn.Sequence;
            if (pending != null && !pending.Observe(turn, diagnostics)) pending = null;
            if (!turn.Live || turn.Key == null || !diagnostics.Begin(turn.Key)) continue;
            var (advice, index) = await Evaluate(turn, source as Simulation, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            pending = new(turn, index);
            if (advice != null) yield return advice;
        }
    }

    private async ValueTask<(Advice?, int)> Evaluate(TableSnapshot turn, Simulation? simulation, CancellationToken token)
    {
        var start = clock.Now;
        var times = ImmutableSortedDictionary.CreateBuilder<Segment, double>();
        if (simulation != null) times[Segment.State] = simulation.StateTime.TotalMilliseconds;
        var key = turn.Key!;
        var actions = turn.Legal!.Actions;
        BoundReference? bound = null;
        Advice? answer = null;
        int? referenceIndex = null, delivered = null;
        Outcome outcome;
        async ValueTask<Outcome> Decide()
        {
            token.ThrowIfCancellationRequested();
            if (start >= turn.Deadline) return Outcome.Timeout;
            if (!turn.IsCurrent(key, clock, token)) return Outcome.Invalid;
            bound = reference?.Invoke(turn);
            if (bound != null)
            {
                if (!turn.Accepts(bound, clock, token)) return Outcome.Invalid;
                referenceIndex = actions.IndexOf(actions.Single(a => a.Id == bound.Value.ActionId));
            }
            var before = clock.Now;
            if (before >= turn.Deadline) return Outcome.Timeout;
            token.ThrowIfCancellationRequested();
            try { answer = await decision.DecideAsync(turn, bound, token); }
            finally { times[Segment.Decision] = (clock.Now - before).TotalMilliseconds; }

            token.ThrowIfCancellationRequested();
            var validation = clock.Now;
            if (validation >= turn.Deadline) return Outcome.Timeout;
            if (answer == null) return Outcome.NoAnswer;
            try
            {
                if (answer.Key != key) return Outcome.Stale;
                if (!ValidAdvice(answer, bound) || answer.Elapsed < TimeSpan.Zero) return Outcome.Invalid;
                var legal = actions.FirstOrDefault(a => a.Id == answer.Action.Id &&
                    JsonElement.DeepEquals(a.Json, answer.Action.Json));
                if (legal == null) return Outcome.Invalid;
                delivered = actions.IndexOf(legal);
                return Outcome.Delivered;
            }
            finally { times[Segment.Validation] = (clock.Now - validation).TotalMilliseconds; }
        }

        try { outcome = await Decide(); }
        catch (OperationCanceledException) { outcome = Outcome.Cancelled; }
        catch (TimeoutException) { outcome = Outcome.Timeout; }
        catch (ContractException) { outcome = Outcome.Invalid; }
        catch (Exception) { outcome = Outcome.Error; }
        var end = clock.Now;
        if (token.IsCancellationRequested) outcome = Outcome.Cancelled;
        else if (end >= turn.Deadline) outcome = Outcome.Timeout;
        times[Segment.Total] = (end - (simulation?.Seen ?? start)).TotalMilliseconds;
        if (outcome != Outcome.Delivered) answer = null;
        int index = diagnostics.Add(new(0, turn.Session.Source, turn.State!.MatchFormat, outcome,
            answer?.Source, referenceIndex.HasValue ? bound?.Source : null, referenceIndex,
            answer == null ? null : delivered, null, answer?.FallbackReason != null,
            answer?.FallbackReason == "timeout", times.ToImmutable()));
        return (answer, index);
    }

    private static bool ValidAdvice(Advice answer, BoundReference? bound)
    {
        if (!Enum.IsDefined(answer.Source) || string.IsNullOrWhiteSpace(answer.Reason) || answer.Action == null)
            return false;
        if (answer.Reference is { } returned && (bound == null || returned.Key != bound.Key ||
            returned.Source != bound.Source || !JsonElement.DeepEquals(returned.Value.Json, bound.Value.Json)))
            return false;
        return answer.Source switch
        {
            AdviceSource.Cloud => bound != null && answer.FallbackReason == null,
            AdviceSource.Akagi => answer.Action.Id == bound?.Value.ActionId,
            _ => true
        };
    }

    // Only compare the next observed self move on the same prefix. Markers do not add events.
    private sealed record Pending(TableSnapshot Window, int Index)
    {
        public bool Observe(TableSnapshot next, Diagnostics diagnostics)
        {
            int n = Window.Prefix.Length;
            if (!next.Live || !next.PrefixComplete || !Window.PrefixComplete || n == 0 ||
                next.Prefix.Length < n || next.Prefix[n - 1].ToJson() != Window.Prefix[n - 1].ToJson()) return false;
            if (next.Prefix.Length == n) return true;
            var item = next.Prefix[n];
            if (item.Actor != Window.State!.Self || item.Move is not { } move) return false;
            var actions = Window.Legal!.Actions;
            for (int i = 0; i < actions.Length; i++)
            {
                var candidate = actions[i].Move;
                if (candidate.Kind == move.Kind && candidate.Tile == move.Tile && candidate.Target == move.Target &&
                    candidate.Tsumogiri == move.Tsumogiri && candidate.Consumed.Select(t => t.Code).Order(StringComparer.Ordinal)
                        .SequenceEqual(move.Consumed.Select(t => t.Code).Order(StringComparer.Ordinal)))
                {
                    diagnostics.Played(Index, i);
                    break;
                }
            }
            return false;
        }
    }
}
