using System.Text;
using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebStream;

internal static class Projection
{
    private static readonly UTF8Encoding Strict = new(false, true);

    private static void Require(bool condition)
    {
        if (!condition) throw new FormatException();
    }

    internal static int Seat(JsonElement value)
    {
        int n = value.GetInt32();
        Require(n is >= 0 and <= 3);
        return n;
    }

    private static long Count(JsonElement value)
    {
        long n = value.GetInt64();
        Require(n >= 0);
        return n;
    }

    private static string Tile(JsonElement value) => value.GetString() switch
    {
        [>= '1' and <= '9', 'm' or 'p' or 's'] or ['5', 'm' or 'p' or 's', 'r']
            or "E" or "S" or "W" or "N" or "P" or "F" or "C" => value.GetString()!,
        _ => throw new FormatException()
    };

    private static T[] ArrayOf<T>(JsonElement value, int length, Func<JsonElement, T> parse)
    {
        Require(value.GetArrayLength() == length);
        return value.EnumerateArray().Select(parse).ToArray();
    }

    private static Dictionary<string, object> ProjectEvent(JsonElement input, int? seat)
    {
        string type = input.GetProperty("type").GetString() ?? throw new FormatException();
        var result = new Dictionary<string, object> { ["type"] = type };
        JsonElement Field(string key) => input.GetProperty(key);
        switch (type)
        {
            case "start_game":
                if (input.TryGetProperty("names", out var names)) Require(names.GetArrayLength() == 4);
                result["id"] = Seat(Field("id"));
                break;
            case "start_kyoku":
                string? wind = Field("bakaze").GetString();
                Require(wind is "E" or "S" or "W" or "N");
                result["bakaze"] = wind!;
                int hand = Field("kyoku").GetInt32();
                Require(hand is >= 1 and <= 4);
                result["kyoku"] = hand;
                result["oya"] = Seat(Field("oya"));
                result["honba"] = Count(Field("honba"));
                result["kyotaku"] = Count(Field("kyotaku"));
                result["scores"] = ArrayOf(Field("scores"), 4, v => v.GetInt32());
                result["dora_marker"] = Tile(Field("dora_marker"));
                var hands = Field("tehais");
                Require(hands.GetArrayLength() == 4);
                result["tehais"] = Enumerable.Range(0, 4).Select(i => i == seat
                    ? ArrayOf(hands[i], 13, Tile) : Enumerable.Repeat("?", 13).ToArray()).ToArray();
                break;
            case "dora":
                result["dora_marker"] = Tile(Field("dora_marker"));
                break;
            case "tsumo" or "dahai" or "reach" or "reach_accepted" or "hora"
                or "chi" or "pon" or "daiminkan" or "kakan" or "ankan":
                int actor = Seat(Field("actor"));
                result["actor"] = actor;
                if (type == "tsumo") result["pai"] = actor == seat ? Tile(Field("pai")) : "?";
                if (type == "dahai") result["tsumogiri"] = Field("tsumogiri").GetBoolean();
                if (type is "dahai" or "chi" or "pon" or "daiminkan" or "kakan")
                    result["pai"] = Tile(Field("pai"));
                if (type is "chi" or "pon" or "daiminkan" or "hora")
                    result["target"] = Seat(Field("target"));
                int count = type switch { "chi" or "pon" => 2, "daiminkan" or "kakan" => 3, "ankan" => 4, _ => 0 };
                if (count > 0) result["consumed"] = ArrayOf(Field("consumed"), count, Tile);
                break;
            case "end_kyoku" or "end_game" or "none" or "ryukyoku":
                break;
            default: throw new FormatException();
        }
        if (type == "ryukyoku" && input.TryGetProperty("reason",out var reason) &&
            reason.ValueKind == JsonValueKind.String)
        {
            var code = reason.GetString() switch {
                "kyushukyuhai" or "kyuushukyuuhai" or "yao9" or "nine_terminals" => "nine_terminals",
                "sufonrenta" or "sufonrenda" or "kaze4" or "four_winds" => "four_winds",
                "suchareach" or "reach4" or "four_riichi" => "four_riichi",
                "sukaikan" or "kan4" or "four_kans" => "four_kans",
                "sanchaho" or "ron3" or "triple_ron" => "triple_ron",
                "fanpai" or "exhaustive" => "exhaustive",
                _ => null
            };
            if (code != null) result["reason"] = code;
        }
        if (type is "hora" or "ryukyoku" or "reach_accepted" or "end_game")
            foreach (string key in new[] { "scores", "deltas" })
                if (input.TryGetProperty(key, out var values) && values.ValueKind != JsonValueKind.Null)
                    result[key] = ArrayOf(values, 4, v => v.GetInt32());
        return result;
    }

    // Keep all supplied operation coordinates, even if inconsistent with the type.
    // The matcher must be able to reject a contradiction instead of inferring a match.
    private static Dictionary<string, object> ProjectAction(JsonElement input)
    {
        var type = input.GetProperty("type").GetString() ?? throw new FormatException();
        var action = new Dictionary<string, object> { ["type"] = type };
        if (input.TryGetProperty("actor", out var who)) action["actor"] = Seat(who);
        if (input.TryGetProperty("pai", out var tile)) action["pai"] = Tile(tile);
        if (input.TryGetProperty("target", out var target)) action["target"] = Seat(target);
        if (input.TryGetProperty("tsumogiri", out var cut)) action["tsumogiri"] = cut.GetBoolean();
        if (input.TryGetProperty("consumed", out var used))
        {
            int count = type switch { "chi" or "pon" => 2, "daiminkan" or "kakan" => 3, "ankan" => 4, _ => 0 };
            Require(count > 0);
            action["consumed"] = ArrayOf(used, count, Tile);
        }
        return action;
    }

    internal static (RowKind Kind, JsonElement Data)? Parse(ReadOnlyMemory<byte> bytes, ref int? seat)
    {
        Strict.GetCharCount(bytes.Span);
        // Reject overflowing floats even in ignored metadata, as in the Python reader.
        var reader = new Utf8JsonReader(bytes.Span);
        while (reader.Read())
            if (reader.TokenType == JsonTokenType.Number && reader.ValueSpan.IndexOfAny((byte)'.', (byte)'e', (byte)'E') >= 0)
                Require(double.IsFinite(reader.GetDouble()));
        using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var input = doc.RootElement;
        string kind = input.GetProperty("kind").GetString() ?? throw new FormatException();
        if (kind is not ("mjai_event" or "bot_reaction")) return null;
        long ts_ms = Count(input.GetProperty("ts_ms"));
        if (kind == "mjai_event")
        {
            var evt = ProjectEvent(input.GetProperty("event"), seat);
            if (evt["type"] is "start_game") seat = (int)evt["id"];
            if (evt["type"] is "end_game") seat = null;
            return (RowKind.MjaiEvent, JsonSerializer.SerializeToElement(new { kind, ts_ms, @event = evt }));
        }

        int actor = Seat(input.GetProperty("actor_id"));
        var action = ProjectAction(input.GetProperty("action"));
        Require(action["type"] is "none" or "dahai" or "reach" or "hora" or "ryukyoku"
            or "chi" or "pon" or "daiminkan" or "kakan" or "ankan");
        if (actor != seat || (action.TryGetValue("actor", out var who) && (int)who != actor)) return null;
        var rawTrigger = input.GetProperty("trigger");
        var trigger = ProjectEvent(rawTrigger, seat);
        // Never turn an inconsistent response into an exact trigger by stripping coordinates.
        foreach (var key in new[] { "actor", "pai", "target", "tsumogiri", "consumed" })
            if (rawTrigger.TryGetProperty(key, out _) && !trigger.ContainsKey(key)) return null;
        var data = new Dictionary<string, object>
        {
            ["kind"] = kind, ["ts_ms"] = ts_ms, ["actor_id"] = actor, ["action"] = action,
            ["trigger"] = trigger
        };
        if (input.TryGetProperty("reaction_ms", out var duration) && duration.ValueKind != JsonValueKind.Null)
        {
            decimal milliseconds = duration.GetDecimal();
            Require(milliseconds is >= 0 and <= long.MaxValue && duration.GetDouble() >= 0);
            data["reaction_ms"] = milliseconds;
        }
        return (RowKind.BotReaction, JsonSerializer.SerializeToElement(data));
    }
}
