using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.GameState;

public sealed partial class Tracker
{
    private bool Locked(int a) => board["riichi"]![a]!.GetValue<bool>();
    private int Remaining => board["remaining"]!.GetValue<int>();
    private bool CurrentDora => board["dora_indicators"]!.AsArray().Count == kans + 1;
    private JsonArray River(int a) => board["discards"]![a]!.AsArray();
    private JsonArray Groups(int a) => board["melds"]![a]!.AsArray();
    private JsonArray Hand => board["hand"]!.AsArray();

    private void Advance(JsonElement e, string kind)
    {
        Require(phase != "reach" || kind == "dahai");
        if (kind == "end_kyoku")
        {
            Require(phase is "win" or "ron" or "result");
            Prefix = Prefix! with { Ended = true };
            phase = "between";
            return;
        }
        Require(phase is not ("win" or "result") && (phase != "ron" || kind == "hora"));
        if (kind == "ryukyoku")
        {
            phase = "result";
            return;
        }
        if (kind is "reach" or "reach_accepted" or "dora")
        {
            Mark(e, kind);
            return;
        }

        int a = Seat(e, "actor");
        var payload = new JsonObject();
        var move = kind;
        switch (kind)
        {
            case "tsumo":
                move = "draw";
                Require(phase is "opening" or "river" or "kan" && Remaining > 0 &&
                    a == (phase == "river" ? (turn + 1) % 4 : turn) && (phase == "kan" || CurrentDora));
                payload["tile"] = a == self ? Code(e.GetProperty("pai")) : null;
                break;
            case "dahai":
                move = phase == "reach" ? "riichi" : "discard";
                var drawn = e.GetProperty("tsumogiri").GetBoolean();
                Require(a == turn && phase is "draw" or "call" or "reach" &&
                    (phase != "call" || !drawn) && (!Locked(a) || drawn));
                payload["tile"] = Code(e.GetProperty("pai"));
                payload["tsumogiri"] = drawn;
                break;
            case "hora":
                int target = Seat(e, "target");
                move = a == target ? "tsumo" : "ron";
                payload["target"] = target;
                if (e.TryGetProperty("pai", out var win) && win.GetString() is not (null or "?"))
                    payload["tile"] = Code(win);
                break;
            case "chi" or "pon" or "daiminkan" or "ankan" or "kakan":
                payload["consumed"] = JsonSerializer.SerializeToNode(e.GetProperty("consumed").EnumerateArray().Select(Code));
                if (kind != "ankan") payload["tile"] = Code(e.GetProperty("pai"));
                if (kind is "chi" or "pon" or "daiminkan") payload["target"] = Seat(e, "target");
                break;
            default: throw new ContractException("unsupported_mjai");
        }
        var item = Event.FromJson(JsonSerializer.Serialize(new
        {
            match_id = matchId, hand_id = Prefix!.HandId, seq = Prefix.Events.Length,
            actor = a, kind = move, payload
        }));
        if (PracticeOperations) ResolveOperation(item, payload);
        if (kind == "hora") Win(item);
        else
        {
            Require(acceptance == null);
            if (a == self && move != "draw")
            {
                var action = payload.DeepClone().AsObject();
                action["id"] = "played";
                action["kind"] = move;
                State.FromJson(board.ToJsonString()).ValidateAction(Action.FromJson(action.ToJsonString()));
            }
            switch (move)
            {
                case "draw":
                    board["remaining"] = Remaining - 1;
                    if (a == self)
                    {
                        Hand.Add(item.Draw!.Code);
                        board["draw"] = item.Draw.Code;
                        passed = passed.OwnDraw(Locked(a));
                    }
                    phase = "draw";
                    break;
                case "discard" or "riichi":
                    if (a == self) Remove(item.Move!.Tile!);
                    River(a).Add(payload);
                    if (move == "riichi")
                    {
                        acceptance = a;
                        if (a == self) Require(MathEngine.Calculate(State.FromJson(board.ToJsonString())).Minimum == 0);
                    }
                    phase = "river";
                    break;
                default: Meld(a, item.Move!, payload); break;
            }
            turn = a;
            if (!PracticeOperations && a != self && (phase == "river" || move is "ankan" or "kakan") &&
                MathEngine.Calculate(State.FromJson(board.ToJsonString())).Minimum == 0)
                passed = PassedWin.Unknown;
        }
        Prefix = Prefix with { Events = Prefix.Events.Add(item) };
    }

    private void Mark(JsonElement e, string kind)
    {
        int? actor = null;
        Tile? tile = null;
        if (kind == "dora")
        {
            Require(!CurrentDora && phase is "kan" or "draw" or "river");
            tile = new(Code(e.GetProperty("dora_marker")));
            board["dora_indicators"]!.AsArray().Add(tile.Code);
        }
        else
        {
            int a = Seat(e, "actor");
            actor = a;
            int score = board["scores"]![a]!.GetValue<int>();
            if (kind == "reach")
            {
                Require(phase == "draw" && a == turn && !Locked(a) && Remaining >= 4 && score >= 1000 &&
                    Groups(a).All(g => g!["kind"]!.GetValue<string>() == "ankan"));
                phase = "reach";
            }
            else
            {
                Require(phase == "river" && acceptance == a);
                board["riichi"]![a] = true;
                board["scores"]![a] = score - 1000;
                board["sticks"] = checked(board["sticks"]!.GetValue<int>() + 1);
                acceptance = null;
            }
        }
        Prefix = Prefix! with { Markers = Prefix.Markers.Add(new(Prefix.Events.Length, kind, actor, tile)) };
    }

    private void Remove(Tile tile)
    {
        var entry = Hand.First(t => t!.GetValue<string>() == tile.Code);
        Hand.Remove(entry);
        board["draw"] = null;
    }

    private void Meld(int a, Move m, JsonObject payload)
    {
        Require(Remaining > 0 && CurrentDora);
        if (m.Kind is "chi" or "pon" or "daiminkan")
        {
            Require(phase == "river" && turn == m.Target && !Locked(a));
            var last = River(turn).Last()!;
            Require(last["tile"]!.GetValue<string>() == m.Tile!.Code);
            last["called_by"] = a;
        }
        else Require(phase == "draw" && a == turn);
        if (m.Kind == "kakan")
        {
            var state = State.FromJson(board.ToJsonString());
            int index = state.Melds[a].IndexOf(state.Melds[a].Single(g => g.Kind == "pon" &&
                g.Consumed.Append(g.Tile!).OrderBy(t => t.Code, StringComparer.Ordinal)
                    .SequenceEqual(m.Consumed.OrderBy(t => t.Code, StringComparer.Ordinal))));
            payload["target"] = state.Melds[a][index].Target;
            Groups(a).RemoveAt(index);
        }
        if (m.Kind is "ankan" or "kakan" or "daiminkan")
        {
            Require(kans < 4);
            kans++;
            phase = "kan";
        }
        else phase = "call";
        if (a == self)
        {
            if (m.Kind == "kakan") Remove(m.Tile!);
            else foreach (var tile in m.Consumed) Remove(tile);
        }
        payload["kind"] = m.Kind;
        Groups(a).Add(payload);
    }

    private void Win(Event item)
    {
        var tile = item.Move!.Tile;
        if (item.Kind == "tsumo")
        {
            Require(phase == "draw" && item.Actor == turn &&
                (turn != self || tile == null || tile.Code == board["draw"]!.GetValue<string>()));
            phase = "win";
            return;
        }
        Require(phase is "river" or "kan" or "ron" && item.Move.Target == turn && winners.Add(item.Actor));
        var prior = Prefix!.Events.Last(x => x.Kind != "ron");
        Require(prior.Kind != "daiminkan" && (tile == null || tile == (prior.Move!.Tile ?? prior.Move.Consumed[0])));
        phase = "ron";
    }
}
