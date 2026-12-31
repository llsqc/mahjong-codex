using MahjongCodex.Domain;

namespace MahjongCodex.Strategy;

public sealed record SearchUpdate(long Version, SearchResult Result, TimeSpan Elapsed);

// Opt-in single worker. At most one replacement can wait behind the currently unwinding search.
public sealed class SearchPool(IClock clock, int maxProbes = 500000, int capacity = 4,
    IReadOnlyList<int>? reds = null) : IAsyncDisposable
{
    private readonly Search search = new(clock, maxProbes, capacity, reds);
    private readonly object gate = new();
    private sealed record Job(long Version, TableSnapshot Turn, TimeSpan Start, TimeSpan Deadline, CancellationTokenSource Stop);
    private Job? current, pending, running;
    private SearchUpdate? update;
    private Task? worker;
    private bool closed;

    public void Submit(long version, TableSnapshot turn, TimeSpan deadline)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(closed, this);
            if (version < 0 || version <= current?.Version) throw new ContractException("stale_version");
            current?.Stop.Cancel();
            if (current != running) current?.Stop.Dispose();
            var start = clock.Now;
            current = pending = new(version, turn, start, deadline, new());
            update = new(version, new("running", 0, Math.Min(2, (turn.State?.Remaining ?? 8) / 4), []), TimeSpan.Zero);
            worker ??= Task.Run(Run);
        }
    }

    public SearchUpdate? Poll(long version)
    {
        lock (gate) return update?.Version == version ? update : null;
    }

    public bool Cancel(long version)
    {
        lock (gate)
        {
            if (update?.Version != version || update.Result.Status != "running") return false;
            current!.Stop.Cancel();
            update = new(version, update.Result with { Status = "cancelled" }, clock.Now - current.Start);
            return true;
        }
    }

    private void Run()
    {
        while (true)
        {
            Job job;
            lock (gate)
            {
                if (pending == null) { worker = null; return; }
                job = running = pending;
                pending = null;
            }
            void Publish(SearchResult result)
            {
                lock (gate)
                {
                    if (job != current || job.Stop.IsCancellationRequested) return;
                    var now = clock.Now;
                    if (result.Status is "running" or "complete" && (now >= job.Deadline || now >= job.Turn.Deadline))
                    {
                        job.Stop.Cancel();
                        result = update!.Result with { Status = "timeout", Probes = result.Probes };
                    }
                    update = new(job.Version, result, now - job.Start);
                }
            }
            try { Publish(search.Analyze(job.Turn, job.Deadline, job.Stop.Token, Publish)); }
            catch (Exception error)
            {
                Publish(new(error is ContractException ? "invalid" : "unavailable", 0,
                    Math.Min(2, (job.Turn.State?.Remaining ?? 8) / 4), []));
            }
            finally
            {
                lock (gate)
                {
                    running = null;
                    if (job != current) job.Stop.Dispose();
                }
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        Task? task;
        lock (gate)
        {
            if (closed) return;
            closed = true;
            current?.Stop.Cancel();
            pending = null;
            update = null;
            task = worker;
        }
        if (task != null) await task.ConfigureAwait(false);
        current?.Stop.Dispose();
    }
}
