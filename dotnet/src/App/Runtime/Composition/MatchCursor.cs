using MahjongCodex.Domain;
using MahjongCodex.GameState;

namespace MahjongCodex.App.Runtime.Composition;

/// <summary>Single-reader cursor over one synthetic match. Never reads past a decision.</summary>
public sealed class MatchCursor : IDisposable
{
    private static long generation;
    private readonly Tracker tracker;
    private readonly IClock clock;
    private IEnumerator<WebRow>? input;
    private TimeSpan previous;
    private bool complete;
    private bool disposed;

    public int EventCount { get; private set; }

    public MatchCursor(IEnumerable<WebRow> rows, string matchId, string format, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(matchId);
        ArgumentNullException.ThrowIfNull(clock);
        if (matchId.Length is < 1 or > 64 ||
            matchId.Any(c => !char.IsAsciiDigit(c) && !char.IsAsciiLetterLower(c) && c != '-'))
            throw new ContractException("incomplete_record");

        this.clock = clock;
        tracker = new(new(TableSourceKind.AkagiLog, Interlocked.Increment(ref generation)), matchId, format);
        input = rows.GetEnumerator();
    }

    public bool Next(out long seq)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        seq = 0;
        if (complete) return false;
        var rows = input ?? throw new ContractException("desynchronized");
        try
        {
            while (rows.MoveNext())
            {
                var row = rows.Current;
                // Same continuity and time guards as Simulation, with the demo's 1-based origin.
                if (row.Seq != EventCount + 1L || row.Seen < previous)
                    throw new ContractException("replay_order");
                if (clock.Now < row.Seen) throw new ContractException("replay_clock");
                var snapshot = tracker.Feed(row);
                var e = row.Data.GetProperty("event");
                if (e.TryGetProperty("annotations", out _) || row.Data.TryGetProperty("annotations", out _))
                    throw new ContractException("record_sidecar");
                if (EventCount == 0 && e.GetProperty("id").GetInt32() != 0)
                    throw new ContractException("incomplete_record");

                previous = row.Seen;
                EventCount = checked(EventCount + 1);
                if (e.GetProperty("type").GetString() == "end_game")
                {
                    // Tracker has verified the hand boundary. Only EOF confirms completion.
                    if (rows.MoveNext()) throw new ContractException("trailing_record");
                    Release();
                    complete = true;
                    return false;
                }

                if (snapshot.Key is { } key && snapshot.IsCurrent(key, clock, CancellationToken.None))
                {
                    seq = snapshot.Sequence;
                    return true;
                }
            }
            throw new ContractException("incomplete_record");
        }
        catch
        {
            Release();
            throw;
        }
    }

    private void Release()
    {
        var rows = input;
        input = null;
        rows?.Dispose();
    }

    public void Dispose()
    {
        disposed = true;
        Release();
    }
}
