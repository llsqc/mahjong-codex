using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.WebMatch;
using MahjongCodex.WebStream;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.WebFlow;

public sealed record PracticePlay(int Hand, long Seq, string Played, bool Drawn,
    string? Suggested, bool? SuggestedDrawn);

public sealed record PracticeEvidence(string Kind, string? Suggested, bool? SuggestedDrawn,
    int? MatchMs, bool Expired, int? DisplayMs, int ThinkMs)
{
    public string? MissReason { get; init; }
}

/// <summary>One ordered, sanitized stream. Consume completed plays before the next game.</summary>
public sealed class PracticeFlow
{
    private readonly Guard guard = new();
    private readonly Matcher matcher = new();
    private readonly IClock clock;
    private readonly string format;
    private readonly HashSet<(long Stamp, int Seat)> starts = [];
    private List<PracticePlay> plays = [];
    private List<PracticeEvidence> evidence = [];
    private Turn? turn;
    private Tracker? tracker;
    private BoundReference? reference;
    private TimeSpan last;
    private long generation, handStamp;

    public PracticeFlow(string format, IClock clock)
    {
        if (format is not ("east_only" or "hanchan")) throw new ArgumentException(nameof(format));
        this.format = format;
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        Plays = plays.AsReadOnly();
        Evidence = evidence.AsReadOnly();
    }

    public TableSnapshot? Snapshot { get; private set; }
    public DecisionContext? CurrentDecision => Suggestion == null ? null : tracker?.Context;
    public BoundReference? CurrentReference => Suggestion == null ? null : reference;
    public bool Direct { get; init; }
    public DecisionContext? ModelWindow => Direct && Snapshot?.Key != null && tracker?.Context?.Key == Snapshot.Key
        && Snapshot.Legal is { Actions.Length: >= 2 } ? tracker.Context : null;

    public bool BindModel(TableSnapshot captured, BoundReference value)
    {
        if (!Direct || reference != null || !ReferenceEquals(Snapshot,captured) ||
            ModelWindow == null || !captured.Accepts(value,clock,default) ||
            value.Source != ReferenceSource.LocalWorker) return false;
        reference=value;
        if (turn != null && Suggestion is { } choice) turn.Bind(choice.Move,clock.Now);
        return true;
    }

    public bool UntilAction { get => matcher.UntilAction; init => matcher = new() { UntilAction = value }; }
    public bool PracticeOperations { get; init; }
    public bool Active => tracker != null;
    public bool Completed { get; private set; }
    public int Hands { get; private set; }
    public IReadOnlyList<PracticePlay> Plays { get; private set; }
    public IReadOnlyList<PracticeEvidence> Evidence { get; private set; }
    public Action? Suggestion
    {
        get
        {
            if (reference == null || Snapshot == null || clock.Now < last ||
                PracticeOperations && Snapshot.Legal?.Actions.Length == 1 ||
                !Snapshot.Accepts(reference, clock, default)) return null;
            return Snapshot.Legal!.Actions.Single(a => a.Id == reference.Value.ActionId);
        }
    }

    // The live reference is revoked on every event. A successful discard match may
    // survive a reach marker or the live deadline, but only for this turn's evidence.
    private sealed class Turn(TimeSpan seen, bool hasWindow, bool untilAction)
    {
        public bool RepeatedEarly { get; set; }
        private Move? matched;
        private int? matchMs, displayMs;

        private int Elapsed(TimeSpan now) =>
            (int)Math.Clamp((now - seen).Ticks / TimeSpan.TicksPerMillisecond, 0, 7_200_000);

        public void Bind(Move move, TimeSpan now)
        {
            int ms = Elapsed(now);
            if (matched != null || move.Tsumogiri == null || now < seen || !untilAction && ms >= 5000) return;
            matched = move;
            matchMs = ms;
        }

        public void Display(TimeSpan now)
        {
            int ms = Elapsed(now);
            if (matchMs <= ms && (untilAction || ms < 5000)) displayMs ??= ms;
        }

        public PracticeEvidence Finish(string kind, TimeSpan now)
        {
            int ms = Elapsed(now);
            return new(kind, matched?.Tile?.Code, matched?.Tsumogiri, matchMs,
                matched != null && !untilAction && ms >= 5000, displayMs, ms)
            {
                MissReason = matched != null ? null : !hasWindow ? "no_window" :
                    RepeatedEarly ? "repeated_early" : "no_match"
            };
        }
    }

    // Suppress stale live replies during prefix replay, retaining already bound archival evidence.
    public void SuspendReference()
    {
        reference = null;
        matcher.Cancel();
    }

    public void MarkDisplayed()
    {
        if (turn != null && Suggestion?.Move.Tsumogiri != null) turn.Display(clock.Now);
    }

    private void Close(bool completed)
    {
        turn = null;
        matcher.Reset();
        tracker = null;
        reference = null;
        Snapshot = null;
        if (!completed && !Completed)
        {
            plays.Clear();
            evidence.Clear();
        }
        Completed = completed;
        if (!completed)
        {
            Hands = 0;
            evidence = [];
            Evidence = evidence.AsReadOnly();
            plays = [];
            Plays = plays.AsReadOnly();
        }
    }

    public void Feed(WebRow row) => Feed(row,null);

    public void Feed(WebRow row, WebRow? recovered)
    {
        var now = clock.Now;
        var gate = guard.Feed(row, now);
        if (gate.Operation == GuardOperation.Drop) return;
        if (gate.Operation == GuardOperation.Reset)
        {
            if (!Completed) Close(false);
            return;
        }
        last = now;
        try
        {
            if (row.Kind == RowKind.MjaiEvent)
            {
                var e = row.Data.GetProperty("event");
                var kind = e.GetProperty("type").GetString();
                if (kind == "start_game")
                {
                    // Guard keeps stream continuity across resets but may reapply old boundaries.
                    var identity = (row.Data.GetProperty("ts_ms").GetInt64(), e.GetProperty("id").GetInt32());
                    if (!starts.Add(identity) || !row.Live)
                    {
                        guard.Desync();
                        return;
                    }
                    Close(false);
                    tracker = new(new(Direct ? TableSourceKind.AkagiDirect : TableSourceKind.AkagiLog, ++generation), $"practice-{generation}", format) { PracticeCalls = true, PracticeOperations = PracticeOperations, UntilAction = UntilAction, ConfirmKanDraw = PracticeOperations };
                }
                if (tracker == null) return;
                var prior = kind == "dahai" && gate.Allow ? Suggestion?.Move : null;
                reference = null;
                Snapshot = tracker.Feed(row with { Live = gate.Allow });
                if (kind == "end_game")
                {
                    Close(true);
                    return;
                }
                if (kind == "start_kyoku")
                {
                    Hands++;
                    handStamp = row.Data.GetProperty("ts_ms").GetInt64();
                }
                if (kind is "tsumo" or "chi" or "pon" && Snapshot.Prefix[^1].Actor == Snapshot.State!.Self)
                    turn = new(row.Seen, Snapshot.Key != null, Snapshot.Deadline == TimeSpan.MaxValue);
                else if (kind == "dahai" && Snapshot.Prefix[^1].Actor == Snapshot.State!.Self)
                {
                    var actual = Snapshot.Prefix[^1].Move!;
                    plays.Add(new(Hands, row.Seq, actual.Tile!.Code, actual.Tsumogiri!.Value,
                        prior?.Tsumogiri != null ? prior.Tile?.Code : null, prior?.Tsumogiri));
                    var category = actual.Kind == "riichi" ? "riichi" :
                        Snapshot.State.Riichi?[Snapshot.State.Self] == true ? "locked" : "normal";
                    evidence.Add(turn?.Finish(category, now) ?? new(category, null, null, null, false, null, 0)
                        { MissReason = "no_window" });
                    turn = null;
                }
                else if (kind is not ("reach" or "dora")) turn = null;
            }
            if (tracker == null || Direct) return;
            // A new hand resets Matcher's trigger history. Reject late replies from prior hands.
            bool usable = gate.Allow && (row.Kind != RowKind.BotReaction ||
                row.Data.GetProperty("ts_ms").GetInt64() >= handStamp);
            var bound = matcher.Feed(row with { Live = usable }, Snapshot, now);
            if (bound == null && PracticeOperations && usable && recovered is { } reply)
                bound = matcher.RecoverEarly(reply,row,Snapshot);
            if (turn != null && matcher.RepeatedEarly) turn.RepeatedEarly = true;
            if (bound != null && Snapshot!.Accepts(bound, clock, default))
            {
                reference = bound;
                if (turn != null && Suggestion is { } suggestion) turn.Bind(suggestion.Move, clock.Now);
            }
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or
            KeyNotFoundException or ArgumentException or OverflowException or System.Text.Json.JsonException)
        {
            guard.Desync();
            Close(false);
        }
    }
}
