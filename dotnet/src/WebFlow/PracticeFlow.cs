using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.WebMatch;
using MahjongCodex.WebStream;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.WebFlow;

public sealed record PracticePlay(int Hand, long Seq, string Played, bool Drawn,
    string? Suggested, bool? SuggestedDrawn);

/// <summary>One ordered, sanitized stream. Consume completed plays before the next game.</summary>
public sealed class PracticeFlow
{
    private readonly Guard guard = new();
    private readonly Matcher matcher = new();
    private readonly IClock clock;
    private readonly string format;
    private readonly HashSet<(long Stamp, int Seat)> starts = [];
    private List<PracticePlay> plays = [];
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
    }

    public TableSnapshot? Snapshot { get; private set; }
    public bool Active => tracker != null;
    public bool Completed { get; private set; }
    public int Hands { get; private set; }
    public IReadOnlyList<PracticePlay> Plays { get; private set; }
    public Action? Suggestion
    {
        get
        {
            if (reference == null || Snapshot == null || clock.Now < last ||
                !Snapshot.Accepts(reference, clock, default)) return null;
            return Snapshot.Legal!.Actions.Single(a => a.Id == reference.Value.ActionId);
        }
    }

    private void Close(bool completed)
    {
        matcher.Reset();
        tracker = null;
        reference = null;
        Snapshot = null;
        if (!completed && !Completed) plays.Clear();
        Completed = completed;
        if (!completed)
        {
            Hands = 0;
            plays = [];
            Plays = plays.AsReadOnly();
        }
    }

    public void Feed(WebRow row)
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
                    tracker = new(new(TableSourceKind.AkagiLog, ++generation), $"practice-{generation}", format);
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
                if (kind == "dahai" && Snapshot.Prefix[^1].Actor == Snapshot.State!.Self)
                {
                    var actual = Snapshot.Prefix[^1].Move!;
                    plays.Add(new(Hands, row.Seq, actual.Tile!.Code, actual.Tsumogiri!.Value,
                        prior?.Tsumogiri != null ? prior.Tile?.Code : null, prior?.Tsumogiri));
                }
            }
            if (tracker == null) return;
            // A new hand resets Matcher's trigger history. Reject late replies from prior hands.
            bool usable = gate.Allow && (row.Kind != RowKind.BotReaction ||
                row.Data.GetProperty("ts_ms").GetInt64() >= handStamp);
            var bound = matcher.Feed(row with { Live = usable }, Snapshot, now);
            if (bound != null && Snapshot!.Accepts(bound, clock, default)) reference = bound;
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or
            KeyNotFoundException or ArgumentException or OverflowException or System.Text.Json.JsonException)
        {
            guard.Desync();
            Close(false);
        }
    }
}
