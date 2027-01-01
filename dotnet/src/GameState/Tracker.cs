using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;
using MahjongCodex.Tiles;

namespace MahjongCodex.GameState;

public sealed record Marker(int AfterEvents, string Kind, int? Actor, Tile? Tile);
public sealed record HandPrefix(string MatchId, string HandId, long SourceSeq, State Opening,
    ImmutableArray<Event> Events, ImmutableArray<Marker> Markers, bool Ended = false)
{
    public string DecisionId => $"{MatchId}/{HandId}/{SourceSeq}";
}

public sealed record DecisionContext(DecisionKey Key, HandPrefix Prefix, ActionWindow Window,
    PassedWin Passed, WinEvents Scoring, Summary Memory);

// Single match, single writer. Guard checks outer continuity including interleaved reactions.
public sealed partial class Tracker : ITracker
{
    private readonly TableSession session;
    private readonly string matchId, format;
    private long epoch, sequence, source = -1;
    private int self, hand;
    private bool failed, finished;
    private string phase = "waiting";
    public HandPrefix? Prefix { get; private set; }
    public Summary? Memory { get; private set; }
    public DecisionContext? Context { get; private set; }

    public Tracker(TableSession session, string matchId, string matchFormat)
    {
        Require(session.Source is TableSourceKind.AkagiLog or TableSourceKind.AkagiDirect && !string.IsNullOrWhiteSpace(matchId)
            && !matchId.Contains('/') && matchFormat is "east_only" or "hanchan");
        (this.session, this.matchId, format) = (session, matchId, matchFormat);
    }

    private static void Require(bool valid)
    {
        if (!valid) throw new ContractException("web_state_invalid");
    }

    public TableSnapshot Feed(WebRow row)
    {
        if (failed) throw new ContractException("desynchronized");
        Context = null;
        try
        {
            Require(!finished && row.Kind == RowKind.MjaiEvent && row.Epoch > 0 &&
                (epoch == 0 || epoch == row.Epoch) && row.Seq > sequence && row.Seen >= TimeSpan.Zero &&
                row.Data.GetProperty("kind").GetString() == "mjai_event");
            epoch = row.Epoch;
            sequence = row.Seq;
            var e = row.Data.GetProperty("event");
            var kind = e.GetProperty("type").GetString()!;
            var next = e.TryGetProperty("seq", out var seq) ? seq.GetInt64() : checked(source + 1);
            Require(next >= 0 && (source == -1 || next == checked(source + 1)));
            source = next;
            var before = phase;
            switch (kind)
            {
                case "start_game":
                    Require(phase == "waiting");
                    self = Seat(e, "id");
                    phase = "between";
                    break;
                case "end_game":
                    Require(phase == "between" && hand > 0);
                    finished = true;
                    Prefix = null;
                    break;
                case "start_kyoku":
                    Require(phase == "between");
                    Open(e);
                    break;
                default:
                    Require(Prefix != null && phase != "between");
                    Prefix = Prefix! with { SourceSeq = source };
                    Advance(e, kind);
                    break;
            }
            if (Prefix == null) return new(session, sequence, SyncStatus.Waiting, row.Live);
            var state = State.FromJson(board.ToJsonString());
            Memory = phase is "between" or "result" or "ron" or "win" ? null :
                StrategyMemory.Summarize(Prefix.DecisionId, state, Memory, acceptance);
            // A delayed marker can complete a replacement draw but cannot reset its deadline.
            var confirm = PracticeOperations && ConfirmKanDraw && kind == "dora" &&
                phase == "draw" && turn == self && CurrentDora && pendingIndicator.HasValue;
            var origin = confirm ? pendingIndicator!.Value : row.Seen;
            pendingIndicator = PracticeOperations && ConfirmKanDraw && row.Live && before == "kan" &&
                kind == "tsumo" && turn == self && !CurrentDora ? row.Seen : null;
            var legal = PracticeOperations ? PracticeDecision(state, confirm ? "tsumo" : kind, row.Live) :
                row.Live && turn == self && kind is ("tsumo" or "chi" or "pon")
                ? Decision(state, before == "kan") : null;
            return new(session, sequence, SyncStatus.Synchronized, row.Live, state, Prefix.Events,
                true, legal == null ? null : Prefix.DecisionId, legal,
                legal == null ? default : UntilAction && PracticeOperations ? TimeSpan.MaxValue : origin + TimeSpan.FromSeconds(5));
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or KeyNotFoundException
            or ArgumentException or OverflowException or IndexOutOfRangeException or JsonException)
        {
            failed = true;
            Prefix = null;
            Memory = null;
            Context = null;
            throw new ContractException("web_state_invalid");
        }
    }

    private static int Seat(JsonElement e, string field)
    {
        int seat = e.GetProperty(field).GetInt32();
        Require(seat is >= 0 and < 4);
        return seat;
    }

    private static string Code(JsonElement e)
    {
        var code = e.GetString();
        const string honors = "ESWNPFC";
        if (code?.Length == 1 && honors.Contains(code)) return $"{honors.IndexOf(code) + 1}z";
        if (code is "5mr" or "5pr" or "5sr") return "0" + code[1];
        Require(code is [>= '1' and <= '9', 'm' or 'p' or 's']);
        return code!;
    }

    private JsonObject board = new();
    private int turn, kans;
    private int? acceptance;
    private readonly HashSet<int> winners = [];
    private PassedWin passed;

    private static readonly TileMath MathEngine = new();
    private static readonly Rules Web = new();
    private static readonly Rules Loose = new(new("web", "strict", "waits", 0, 0));

    private void Open(JsonElement e)
    {
        var hands = e.GetProperty("tehais");
        Require(hands.GetArrayLength() == 4 && hands[self].GetArrayLength() == 13);
        turn = Seat(e, "oya");
        phase = "opening";
        kans = 0;
        acceptance = null;
        winners.Clear();
        passed = PassedWin.Clear;
        pendingChoices = null;
        pendingWait = false;
        Memory = null;
        board = JsonSerializer.SerializeToNode(new
        {
            match_format = format, round_wind = e.GetProperty("bakaze").GetString(),
            round_number = e.GetProperty("kyoku").GetInt32(), honba = e.GetProperty("honba").GetInt32(),
            sticks = e.GetProperty("kyotaku").GetInt32(), self, dealer = turn,
            scores = e.GetProperty("scores").EnumerateArray().Select(x => x.GetInt32()),
            hand = hands[self].EnumerateArray().Select(Code), draw = (string?)null,
            discards = EmptyRows(), melds = EmptyRows(),
            dora_indicators = new[] { Code(e.GetProperty("dora_marker")) }
        })!.AsObject();
        var opening = State.FromJson(board.ToJsonString());
        Require(opening.RoundWind != null);
        Prefix = new(matchId, (++hand).ToString(), source, opening, [], []);
        board["riichi"] = JsonSerializer.SerializeToNode(new bool[4]);
        board["remaining"] = 70;
        board["history_complete"] = true;
        board["rule_profile"] = "web";
        static int[][] EmptyRows() => [[], [], [], []];
    }

    // Practice matches against the enumerated legal subset, including kuikae restrictions.
    // Other consumers still require a fully selectable hand after a call.
    public bool UntilAction { get; init; }
    public bool PracticeCalls { get; init; }

    private LegalActions? Decision(State s, bool replacement)
    {
        if (passed == PassedWin.Unknown || Locked(self) || s.Scores.Any(v => v < 0)
            || !CurrentDora || replacement && s.Remaining == 0) return null;
        bool first = s.Melds.All(g => g.IsEmpty) && s.Discards[self].IsEmpty;
        if (first && s.Hand.Cast<Tile>().Where(t => t.Code[1] == 'z' || t.Code[0] is '1' or '9')
            .Distinct().Count() >= 9) return null;
        var w = new ActionWindow(phase == "draw" ? "draw" : "after_call", null, null, []);
        var legal = Web.Inspect(s, w, passed, null).Legal;
        if (!legal.Complete || legal.Actions.IsEmpty || phase == "call" && !PracticeCalls && !legal.Actions.Select(a => a.Move.Tile).ToHashSet().SetEquals(s.Hand)
            || phase == "draw" && (s.Remaining < 4 || s.Scores[self] < 1000)
            && !Loose.Inspect(s, w, passed, null).Legal.Complete) return null;
        var scoring = new WinEvents(FirstDraw: first, Last: s.Remaining == 0, KanWin: replacement);
        Context = new(new(session, Prefix!.DecisionId), Prefix, w, passed, scoring, Memory!);
        return legal;
    }
}
