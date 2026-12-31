using System.Collections.Immutable;
using System.Text.Json;
using MahjongCodex.Domain;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Akagi;

// The domain event list excludes hand boundaries and marker-only source rows.
public sealed record ReplayContext(DecisionKey Key, State Opening, ImmutableArray<Marker> Markers);
public sealed record Marker(int AfterEvents, string Kind, int? Actor = null, Tile? Tile = null);

public sealed class WorkerException(AdapterFailure failure) : Exception(failure.ToString())
{
    public AdapterFailure Failure { get; } = failure;
}

internal static class Protocol
{
    private static void Require(bool valid)
    {
        if (!valid) throw new WorkerException(AdapterFailure.Invalid);
    }

    internal static byte[] Frame(long serial, TableSnapshot turn, ReplayContext context)
    {
        var s = context.Opening;
        var state = turn.State!;
        Require(context.Key == turn.Key && !context.Markers.IsDefault && turn.Prefix[0].Seq == 0 &&
            s.Self == state.Self && s.RoundWind != null && s.RoundNumber != null && s.Dealer != null &&
            s.Honba != null && s.Sticks != null && !s.Scores.Contains(null) && s.Hand.Length == 13 &&
            !s.Hand.Contains(null) && s.Draw == null && s.Melds.All(x => x.IsEmpty) &&
            s.Discards.All(x => x.IsEmpty) && s.DoraIndicators is [not null] &&
            s.RoundWind == state.RoundWind && s.RoundNumber == state.RoundNumber &&
            s.Dealer == state.Dealer && s.Honba == state.Honba);
        CheckWindow(turn);
        var hands = Enumerable.Range(0, 4).Select(i => i == s.Self
            ? s.Hand.Select(t => t!.Code).ToArray() : Enumerable.Repeat("?", 13).ToArray());
        var rows = new List<object>
        {
            new { type = "start_game", names = new[] { "a", "b", "c", "d" } },
            new { type = "start_kyoku", bakaze = s.RoundWind, kyoku = s.RoundNumber, oya = s.Dealer,
                honba = s.Honba, kyotaku = s.Sticks, scores = s.Scores, tehais = hands,
                dora_marker = s.DoraIndicators[0]!.Code }
        };

        int cursor = 0;
        var pending = new HashSet<int>();
        var dora = s.DoraIndicators.ToBuilder();
        foreach (var e in turn.Prefix)
        {
            int? reach = null;
            while (cursor < context.Markers.Length && context.Markers[cursor].AfterEvents == e.Seq)
            {
                var marker = context.Markers[cursor++];
                Require(reach == null);
                if (marker.Kind == "dora")
                {
                    Require(marker.Actor == null && marker.Tile != null);
                    dora.Add(marker.Tile);
                    rows.Add(new { type = "dora", dora_marker = marker.Tile!.Code });
                    continue;
                }
                Require(marker.Actor is >= 0 and <= 3 && marker.Tile == null);
                int seat = marker.Actor!.Value;
                if (marker.Kind == "reach")
                {
                    Require(pending.Add(seat));
                    reach = seat;
                }
                else Require(marker.Kind == "reach_accepted" && pending.Remove(seat));
                rows.Add(new { type = marker.Kind, actor = seat });
            }
            int actor = e.Actor;
            Require(reach == (e.Kind == "riichi" ? actor : null));
            var move = e.Move;
            var pai = move?.Tile?.Code;
            var consumed = move?.Consumed.Select(t => t.Code);
            rows.Add(e.Kind switch
            {
                "draw" when actor != s.Self || e.Draw != null =>
                    new { type = "tsumo", actor, pai = e.Draw?.Code ?? "?" },
                "discard" or "riichi" => new { type = "dahai", actor, pai, tsumogiri = move!.Tsumogiri },
                "chi" or "pon" or "daiminkan" => new { type = e.Kind, actor, pai, consumed, target = move!.Target },
                "ankan" => new { type = e.Kind, actor, consumed },
                "kakan" => new { type = e.Kind, actor, pai, consumed },
                _ => throw new WorkerException(AdapterFailure.Invalid)
            });
        }
        Require(cursor == context.Markers.Length && dora.SequenceEqual(state.DoraIndicators));
        var request = new { decision_id = context.Key.DecisionId, seat = s.Self, events = rows };
        return JsonSerializer.SerializeToUtf8Bytes(new { serial, request });
    }

    private static void CheckWindow(TableSnapshot turn)
    {
        var last = turn.Prefix[^1];
        foreach (var action in turn.Legal!.Actions)
        {
            var m = action.Move;
            if (last.Actor == turn.State!.Self)
            {
                if (last.Kind is "chi" or "pon")
                    Require(m.Kind == "discard" && m.Tsumogiri == false);
                else
                    Require(last.Kind == "draw" && last.Draw == turn.State.Draw &&
                        m.Kind is "discard" or "riichi" or "tsumo" or "ankan" or "kakan" or "pass");
                continue;
            }
            Require(last.Kind is "discard" or "riichi" or "ankan" or "kakan");
            if (m.Kind == "pass") continue;
            Require(m.Target == last.Actor && m.Kind is "chi" or "pon" or "daiminkan" or "ron");
            if (last.Kind is "ankan" or "kakan") Require(m.Kind == "ron");
            if (m.Tile != null) Require(last.Kind == "ankan"
                ? last.Move!.Consumed.Contains(m.Tile) : last.Move!.Tile == m.Tile);
        }
    }

    internal static BoundReference Parse(ReadOnlySpan<byte> line, long serial, TableSnapshot turn)
    {
        var frame = JsonElement.Parse(line, new JsonDocumentOptions { AllowDuplicateProperties = false });
        Require(frame.ValueKind == JsonValueKind.Object && frame.GetPropertyCount() == 2 &&
            frame.GetProperty("serial").GetInt64() == serial);
        var reply = frame.GetProperty("reply");
        if (reply.TryGetProperty("error", out var error))
        {
            Require(reply.GetPropertyCount() == 1);
            throw new WorkerException(error.GetString() switch
            {
                "unsupported" => AdapterFailure.Unsupported,
                "unavailable" => AdapterFailure.Unavailable,
                _ => AdapterFailure.Invalid
            });
        }
        var key = turn.Key!;
        Require(reply.GetPropertyCount() == 3 && reply.GetProperty("decision_id").GetString() == key.DecisionId);
        var ranked = reply.GetProperty("ranked");
        Require(ranked.GetArrayLength() is >= 1 and <= 3 &&
            JsonElement.DeepEquals(reply.GetProperty("first"), ranked[0]));
        var actions = turn.Legal!.Actions;
        var ids = new List<string> { Action.MatchSignature(ranked[0].GetRawText(), actions).Id };
        foreach (var other in ranked.EnumerateArray().Skip(1))
        {
            if (other.ValueKind == JsonValueKind.Null) continue;
            try
            {
                string id = Action.MatchSignature(other.GetRawText(), actions).Id;
                if (!ids.Contains(id)) ids.Add(id);
            }
            catch (ContractException) { /* Secondary signatures may be outside our legal set. */ }
        }
        var value = Reference.FromJson(JsonSerializer.Serialize(new
            { decision_id = key.DecisionId, action_id = ids[0], ranked = ids }));
        return new(key, ReferenceSource.LocalWorker, value);
    }
}
