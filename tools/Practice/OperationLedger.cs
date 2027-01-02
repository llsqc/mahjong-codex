using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Replay;
using MahjongCodex.WebFlow;

namespace MahjongCodex.Practice;

// One open opportunity at a time. A discard may close a draw and open a
// reaction for another seat. Only the local player's opportunities are kept.
internal sealed class OperationLedger(IClock clock)
{
    readonly List<PracticeOperation> entries = [];
    PracticeOperation? current;
    DecisionKey? key;
    TimeSpan opened;
    bool otherWinner;
    int self;
    long lastDiscard;
    int Elapsed => (int)Math.Clamp((clock.Now - opened).TotalMilliseconds,0,7_200_000);
    public int Count => entries.Count;
    public PracticeOperation[]? Snapshot(long seq)
    {
        if (current != null)
            return [.. entries, current with { EndSeq = seq, ElapsedMs = Elapsed }];
        return entries.Count == 0 ? null : [.. entries];
    }

    public void Reference(PracticeFlow flow, bool displayed = false)
    {
        if (current is not { Scope:"choice" } op || key == null || flow.Snapshot?.Key != key ||
            flow.Suggestion is not { } action) return;
        string code = PracticeOperation.Code(action.Move,op.Tile);
        int ms = Elapsed;
        if (!flow.UntilAction && ms >= 5000 || !op.Choices.Contains(code)) return;
        if (op.Suggested == null)
            op = op with { Suggested = code, MatchMs = ms, UntilAction = flow.UntilAction };
        if (displayed && op.Suggested == code && op.DisplayMs == null)
            op = op with { DisplayMs = ms };
        current = op;
    }

    void Close(long seq, string outcome, string? actual = null)
    {
        if (current == null) return;
        entries.Add(current with { EndSeq = seq, Actual = actual, Outcome = outcome, ElapsedMs = Elapsed });
        current = null;
        key = null;
        otherWinner = false;
    }

    static bool Nine(State s) =>
        s.Discards[s.Self].IsEmpty && s.Melds.All(g => g.IsEmpty) &&
        s.Hand.OfType<Tile>().Where(t => t.Code[1] == 'z' || t.Code[0] is '1' or '9').Distinct().Count() >= 9;

    static string DrawType(JsonElement e, State state)
    {
        if (e.TryGetProperty("reason",out var cause) && cause.GetString() is
            "nine_terminals" or "four_winds" or "four_riichi" or "four_kans" or "triple_ron" or "exhaustive")
            return cause.GetString()!;
        // A score delta, timing or a bot reply cannot identify an abortive draw.
        return state.Remaining == 0 ? "exhaustive" : "unknown";
    }

    public void Accepted(JsonElement e, long seq, TimeSpan seen, PracticeFlow flow, bool recovering)
    {
        string trigger = e.GetProperty("type").GetString()!;
        if (trigger == "start_game") { self = e.GetProperty("id").GetInt32(); return; }
        if (trigger == "dora")
        {
            if (!recovering && current is { Trigger:"tsumo", Scope:"uncertain", Choices.Length:0 } draw &&
                flow.Snapshot is { Key: not null, Legal: { Complete:true, Actions.Length:>0 } legalAfterKan } confirmed)
            {
                key = confirmed.Key;
                var list = legalAfterKan.Actions.Select(a => PracticeOperation.Code(a.Move,draw.Tile)).ToArray();
                current = draw with { Choices = list, Scope = list.Length == 1 ? "forced" : "choice" };
            }
            return;
        }
        if (trigger is "reach" or "reach_accepted") return;
        int actor = e.TryGetProperty("actor",out var seat) ? seat.GetInt32() : -1;
        var snapshot = flow.Snapshot;
        var s = snapshot?.State;
        if (trigger is "end_kyoku" or "end_game" or "start_kyoku" || s == null)
        {
            Close(seq,otherWinner ? "interrupted" : "unknown");
            return;
        }
        if (trigger == "ryukyoku")
        {
            string reason = DrawType(e,s);
            if (reason == "nine_terminals" && current is { Trigger:"tsumo" } o && o.Choices.Contains("nine_terminals"))
                Close(seq,"observed","nine_terminals");
            else Close(seq,"unknown");
            entries.Add(new(flow.Hands,seq,seq,trigger,-1,null,"result",[],null,null,reason,null,null,0));
            return;
        }
        var last = snapshot!.Prefix[^1];
        if (trigger == "dahai") lastDiscard = seq;
        if (trigger == "hora" && actor != self)
        {
            // A second winner may still be us. Wait for end_kyoku before declaring interruption.
            otherWinner = true;
            return;
        }
        if (actor == self && last.Move is { } actual)
        {
            string? winTile = current?.Tile;
            if (trigger == "hora" && winTile == null)
            {
                var origin = snapshot.Prefix.LastOrDefault(x => x.Kind is not ("ron" or "tsumo"));
                winTile = origin?.Draw?.Code ?? origin?.Move?.Tile?.Code ?? origin?.Move?.Consumed.FirstOrDefault()?.Code;
            }
            var action = PracticeOperation.Code(actual,winTile);
            if (current != null) Close(seq,"observed",action);
            else if (trigger is not ("chi" or "pon"))
                entries.Add(new(flow.Hands,seq,seq,trigger,actor,actual.Tile?.Code ?? winTile,
                    "uncertain",[],null,action,"observed",null,null,0));
            else
            {
                // The call itself and the subsequent discard are separate decisions.
                // Store an unbound call against the preceding opponent discard.
                var cause = snapshot.Prefix[^2];
                entries.Add(new(flow.Hands,lastDiscard,seq,"dahai",cause.Actor,cause.Move?.Tile?.Code,
                    "uncertain",[],null,action,"observed",null,null,0));
            }
        }
        else if (current != null)
        {
            // The table advanced without a call. This proves no claim, not a button click.
            Close(seq,trigger == "tsumo" && current.Choices.Contains("pass") ? "unclaimed" : "interrupted");
        }

        bool own = actor == self && trigger is "tsumo" or "chi" or "pon";
        bool response = actor != self && trigger is "dahai" or "kakan" or "ankan";
        if (!own && !response) return;
        string? tile = last.Draw?.Code ?? last.Move?.Tile?.Code ?? last.Move?.Consumed.FirstOrDefault()?.Code;
        string[] choices = snapshot.Key != null && snapshot.Legal is { Complete:true } legal
            ? legal.Actions.Select(a => PracticeOperation.Code(a.Move,tile)).ToArray() : [];
        if (response && choices.All(x => x == "pass")) return;
        bool nine = trigger == "tsumo" && Nine(s);
        if (nine) choices = ["nine_terminals"];
        string scope = recovering ? "recovery" : nine || choices.Length == 0 ? "uncertain" :
            choices.Length == 1 ? "forced" : "choice";
        opened = seen;
        key = snapshot.Key;
        current = new(flow.Hands,seq,seq,trigger,actor,tile,scope,choices,null,null,"unknown",null,null,0);
    }
}
