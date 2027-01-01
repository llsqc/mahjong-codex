using MahjongCodex.Domain;
using MahjongCodex.Replay;
using MahjongCodex.WebFlow;
using MahjongCodex.WebStream;
using MahjongCodex.WebStream.Discovery;

namespace MahjongCodex.Practice;

// The host consumes at most one new game. Never change files, infer a missed event or request advice.
public sealed class Session : IAsyncDisposable
{
    readonly Tail tail;
    readonly ReplayBoundary boundary = new();
    readonly RoundLedger ledger = new();
    readonly OperationLedger operations;
    public bool Recovering => boundary.Muted;
    public int Recoveries => boundary.Recoveries;
    // Check expiry on every tick, but skip formatting an unchanged table.
    public int PollDelayMs => Flow.Active && !Recovering ? 20 : 100;
    long renderedRows = -1;
    bool renderedAdvice;
    public string? NextScreen() => TakeUpdate() ? PracticeText.Screen(this,format) : null;
    public double ReadMs { get; private set; }
    public double ProcessMs { get; private set; }

    internal bool TakeUpdate()
    {
        if (Finished) return false;
        bool advice = Flow.Suggestion != null;
        if (Rows == renderedRows && advice == renderedAdvice) return false;
        renderedRows = Rows;
        renderedAdvice = advice;
        return true;
    }

    public void MarkDisplayed()
    {
        if (!Recovering && !Finished)
        {
            Flow.MarkDisplayed();
            operations.Reference(Flow, displayed:true);
        }
    }
    readonly string format, home;
    readonly IClock clock;

    public Session(string path, string format, string home, IClock clock)
        : this(() => Tail.BindPractice(path), format, home, clock) { }

    public Session(PracticeSource source, string format, string home, IClock clock)
        : this(source.Open, format, home, clock) { }

    private Session(Func<Tail> open, string format, string home, IClock clock)
    {
        this.format = format;
        this.home = home;
        this.clock = clock;
        Flow = new(format, clock) { PracticeOperations = true };
        operations = new(clock);
        tail = open();
    }
    public PracticeFlow Flow { get; }
    public long? Slot { get; private set; }
    public long Responses { get; private set; }
    public long Rows { get; private set; }
    public bool Finished { get; private set; }

    public async Task Poll(CancellationToken token)
    {
        if (Finished) return;
        try { await Consume(token); }
        catch
        {
            Finished = true;
            Flow.SuspendReference();
            throw;
        }
    }

    private async Task Consume(CancellationToken token)
    {
        var readStart = clock.Now;
        var batch = await tail.PollAsync(readStart, token);
        var read = clock.Now;
        ReadMs = (read - readStart).TotalMilliseconds;
        foreach (var input in batch)
        {
            Rows++;
            if (input.Kind == RowKind.BotReaction) Responses++;
            if (!boundary.Forward(input, out var row))
            {
                if (Recovering) Flow.SuspendReference();
                continue;
            }
            bool started = Flow.Active;
            var previous = Flow.Snapshot;
            bool start = row.Kind == RowKind.MjaiEvent &&
                row.Data.GetProperty("event").GetProperty("type").GetString() == "start_game";
            Flow.Feed(row);
            if (row.Kind == RowKind.MjaiEvent && (Flow.Completed ||
                Flow.Active && !ReferenceEquals(previous, Flow.Snapshot)))
            {
                var e = row.Data.GetProperty("event");
                boundary.Remember(e);
                ledger.Accepted(e, input.Seq, Flow, previous?.State);
                operations.Accepted(e, input.Seq, row.Seen, Flow, Recovering);
            }
            if (!Recovering) operations.Reference(Flow);
            if (Flow.Completed)
            {
                Finished = true;
                if (operations.Count > 0)
                {
                    var game = ledger.Finish(format, Flow, Recoveries) with { Operations = operations.Finish() };
                    token.ThrowIfCancellationRequested();
                    Slot = PracticeJournal.Save(home, game);
                }
                return;
            }
            if ((started || start) && !Flow.Active) throw new InvalidDataException("sync_lost");
        }
        ProcessMs = (clock.Now - read).TotalMilliseconds;
    }

    public ValueTask DisposeAsync() => tail.DisposeAsync();
}
