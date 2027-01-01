using MahjongCodex.Replay;

namespace MahjongCodex.Practice;

// One writer per game. A newer snapshot contains all closed decisions in its predecessor.
// At most one pending snapshot keeps slow storage off the live ingestion path.
internal sealed class CheckpointWriter(string home)
{
    readonly object gate = new();
    Task? worker;
    PracticeGame? pending;
    public Guid Id { get; } = Guid.NewGuid();
    public volatile bool Failed;

    public void Enqueue(PracticeGame snapshot)
    {
        lock (gate)
        {
            pending = snapshot;
            worker ??= Task.Run(Write);
        }
    }

    void Write()
    {
        while (true)
        {
            PracticeGame next;
            lock (gate)
            {
                if (pending == null) { worker = null; return; }
                next = pending;
                pending = null;
            }
            try { PracticeJournal.SaveCheckpoint(home, Id, next); Failed = false; }
            catch (Exception e) when (Storage(e)) { Failed = true; }
        }
    }

    static bool Storage(Exception e) => e is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException;

    public Task Drain() { lock (gate) return worker ?? Task.CompletedTask; }

    // The journal has committed. A cleanup failure cannot invalidate the final slot.
    public void Committed()
    {
        try { PracticeJournal.ClearCheckpoint(home, Id); }
        catch (Exception e) when (Storage(e)) { Failed = true; }
    }
}
