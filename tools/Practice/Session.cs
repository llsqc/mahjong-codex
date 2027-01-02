using MahjongCodex.Domain;
using MahjongCodex.Replay;
using MahjongCodex.WebFlow;
using MahjongCodex.WebStream;
using MahjongCodex.WebStream.Discovery;

namespace MahjongCodex.Practice;

// The host consumes at most one new game. Never change files, infer a missed event or request advice.
public sealed partial class Session : IAsyncDisposable
{
    readonly Tail? tail;
    readonly PracticeBoundary boundary = new();
    readonly RecoveryReplies replies = new();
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

    // Only a previously acknowledged action on the exact unchanged decision can be recalled.
    // This never reactivates a reference, highlight, match or display timestamp.
    TableSnapshot? displayedOn;
    MahjongCodex.Domain.Action? displayed;
    public MahjongCodex.Domain.Action? DisplayedThisTurn =>
        !Recovering && !Finished && ReferenceEquals(displayedOn,Flow.Snapshot) ? displayed : null;

    public void MarkDisplayed()
    {
        if (!Recovering && !Finished)
        {
            Flow.MarkDisplayed();
            operations.Reference(Flow, displayed:true);
            if (Flow.Suggestion is { } shown)
            {
                displayedOn = Flow.Snapshot;
                displayed = shown;
                Checkpoint();
            }
        }
    }
    readonly string format, home;
    readonly IClock clock;

    public Session(string path, string format, string home, IClock clock)
        : this(() => Tail.BindPractice(path), format, home, clock) { }

    public Session(PracticeSource source, string format, string home, IClock clock)
        : this(source.Open, format, home, clock) { }

    private Session(Func<Tail>? open, string format, string home, IClock clock, bool directMode=false)
    {
        this.format = format;
        this.home = home;
        this.clock = clock;
        Flow = new(format, clock) { PracticeOperations = true, Direct=directMode, UntilAction=!directMode };
        operations = new(clock);
        tail = open?.Invoke();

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
            if (writer != null) await writer.Drain();
            throw;
        }
    }

    private async Task Consume(CancellationToken token)
    {
        if (direct != null) { await PollDirect(token); return; }
        var readStart = clock.Now;
        var batch = await tail!.PollAsync(readStart, token);
        var read = clock.Now;
        ReadMs = (read - readStart).TotalMilliseconds;
        foreach (var input in batch)
        {
            token.ThrowIfCancellationRequested();
            if (writer == null && tail.FirstGameKey != Guid.Empty)
            {
                var id = tail.FirstGameKey;
                lease = new GameLease(id);
                existing = PracticeJournal.OpenCheckpoint(home,id) != null;
                writer = new CheckpointWriter(home,id);
            }
            Apply(input);
            if (!Flow.Completed) continue;
            Finished = true;
            await writer!.Drain();
            if (operations.Count > 0)
            {
                var game = Snapshot();
                token.ThrowIfCancellationRequested();
                if (existing)
                    Slot = PracticeJournal.SaveRecovered(home,writer.Id,game);
                else
                {
                    Slot = PracticeJournal.Save(home,game);
                    writer.Committed();
                }
            }
            return;
        }
        ProcessMs = (clock.Now - read).TotalMilliseconds;
    }

    // Keep text only. A review must never be usable as a live action or model reference.
    internal sealed record AnalysisNote(DecisionKey Key, string ActionId, string Akagi, string? Codex = null)
    {
        public string Text => "Akagi 参考 · " + Akagi + (Codex == null ? "" : "    " + Codex);
    }
    internal AnalysisNote? Note { get; private set; }

    internal AnalysisNote? PreviousNote { get; private set; }

    // Only the matching text slot may receive a late answer. Never revive a live suggestion.
    static AnalysisNote? WithAnswer(AnalysisNote? note, Advice? answer) =>
        note is { Codex:null } && answer is { Source:AdviceSource.Cloud, Reference:{} bound } &&
        answer.Key == note.Key && bound.Key == note.Key && bound.Value.ActionId == note.ActionId
            ? note with { Codex = $"Codex · {PracticeText.Advice(answer.Action)}    {answer.Reason}" }
            : note;

    internal bool RememberAnswers(Advice? current, Advice? previous)
    {
        var before = (Note, PreviousNote);
        Note = WithAnswer(Note, current);
        PreviousNote = WithAnswer(PreviousNote, previous);
        return before != (Note, PreviousNote);
    }

    private void Apply(WebRow input)
    {
        int count = operations.Count;
        Rows++;
        if (input.Kind == RowKind.BotReaction) Responses++;
        if (!boundary.Forward(input, out var row))
        {
            replies.Ignored(input,Flow.Active);
            if (Recovering)
            {
                displayedOn = null;
                displayed = null;
                Flow.SuspendReference();
                Note = PreviousNote = null;
            }
            return;
        }
        if (row.Kind == RowKind.MjaiEvent) { displayedOn = null; displayed = null; }
        bool started = Flow.Active;
        var previous = Flow.Snapshot;
        bool start = row.Kind == RowKind.MjaiEvent &&
            row.Data.GetProperty("event").GetProperty("type").GetString() == "start_game";
        var candidate = replies.Candidate(row,boundary.BetweenHandsResume,Recovering);
        int previousHands = Flow.Hands, previousPlays = Flow.Plays.Count;
        Flow.Feed(row,candidate);
        // Observe each row: a fast discard can share a polling batch with its reaction.
        if (Recovering || !Flow.Active || Flow.Hands != previousHands || Flow.Snapshot?.Session != previous?.Session)
            Note = PreviousNote = null;
        else if (Flow.Plays.Count > previousPlays)
        {
            // Only our own accepted discard advances the two slots, even without a reference.
            PreviousNote = Note;
            Note = null;
        }
        if (!Recovering && Flow.Snapshot is { Key: {} key, Legal.Actions.Length: > 1 })
        {
            if (Note?.Key != key) Note = null;
            if (Note == null && Flow.Suggestion is {} suggestion && Flow.CurrentReference is {} bound)
                Note = new(key, bound.Value.ActionId, PracticeText.Advice(suggestion));
        }
        replies.After(row,Flow.Snapshot);
        if (row.Kind == RowKind.MjaiEvent && (Flow.Completed ||
            Flow.Active && !ReferenceEquals(previous, Flow.Snapshot)))
        {
            var e = row.Data.GetProperty("event");
            boundary.Remember(e);
            ledger.Accepted(e, input.Seq, Flow, previous?.State);
            operations.Accepted(e, input.Seq, row.Seen, Flow, Recovering);
        }
        if (!Recovering) operations.Reference(Flow);
        if ((started || start) && !Flow.Active && !Flow.Completed)
            throw new InvalidDataException("sync_lost");
        if (Flow.Active && (count != operations.Count || Flow.Suggestion != null ||
            row.Kind == RowKind.MjaiEvent && row.Data.GetProperty("event").GetProperty("type").GetString()
                is "start_kyoku" or "end_kyoku" or "hora" or "ryukyoku")) Checkpoint();
    }

    CheckpointWriter? writer;
    GameLease? lease;
    bool existing;
    public Guid CheckpointId => writer?.Id ?? Guid.Empty;
    public bool CheckpointFailed => writer?.Failed == true;
    PracticeGame Snapshot()
    {
        var game = ledger.Snapshot(format, Flow, Recoveries) with { Operations = operations.Snapshot(Rows) };
        if (Flow.UntilAction && game.Details is {} details)
            for (int i=0;i<details.Length;i++)
                if (details[i] is { ThinkMs: >= 5000, MatchMs: not null })
                    details[i]=details[i] with { UntilAction=true };
        return game;
    }

    void Checkpoint()
    {
        if (!existing && writer != null && Flow.Hands > 0 && !Finished) writer.Enqueue(Snapshot());
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (direct != null) await CloseDirect();
            if (tail != null) await tail.DisposeAsync();
            if (writer != null) await writer.Drain();
        }
        finally { lease?.Dispose(); }
    }
}
