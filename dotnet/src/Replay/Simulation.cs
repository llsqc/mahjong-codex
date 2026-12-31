using System.Runtime.CompilerServices;
using MahjongCodex.Domain;
using MahjongCodex.GameState;

namespace MahjongCodex.Replay;

// In-memory MJAI only. Rebuild from scratch on each enumeration, never prefetch.
public sealed class Simulation(IEnumerable<WebRow> rows, TableSession session, string matchId,
    string format, IClock clock) : ITableSource
{
    public TableSession Session => session;
    internal TimeSpan StateTime { get; private set; }
    internal TimeSpan Seen { get; private set; }

    public async IAsyncEnumerable<TableSnapshot> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        var tracker = new Tracker(session, matchId, format);
        long? previous = null;
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (previous.HasValue && (row.Seq != previous + 1 || row.Seen < Seen))
                throw new ContractException("replay_order");
            previous = row.Seq;
            Seen = row.Seen;
            var start = clock.Now;
            if (start < Seen) throw new ContractException("replay_clock");
            var turn = tracker.Feed(row);
            StateTime = clock.Now - start;
            yield return turn;
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

// Reproducible legal choices for synthetic runs only. No model, ranking or reference.
public sealed class SeededDecision(int seed) : IDecision
{
    private readonly Random random = new(seed);

    public ValueTask<Advice?> DecideAsync(TableSnapshot turn, BoundReference? reference, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var legal = turn.Legal!.Actions;
        return ValueTask.FromResult<Advice?>(new(turn.Key!, legal[random.Next(legal.Length)],
            AdviceSource.Offline, "simulation", TimeSpan.Zero));
    }
}
