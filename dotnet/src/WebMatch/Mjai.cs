using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebMatch;

internal sealed record Trigger(int Actor, string Kind, string? Tile, int? Target, bool? Cut, string Used)
{
    internal static Trigger From(Event e) => new(e.Actor, e.Kind == "riichi" ? "discard" : e.Kind,
        e.Draw?.Code ?? e.Move?.Tile?.Code, e.Move?.Target, e.Move?.Tsumogiri,
        e.Move == null ? "" : string.Concat(e.Move.Consumed.Select(t => t.Code)));

    internal static int Seat(JsonElement value) =>
        value.GetInt32() is >= 0 and <= 3 and var seat ? seat : throw new FormatException();

    private static string Code(JsonElement value)
    {
        const string honors = "ESWNPFC";
        return value.GetString() switch
        {
            [var c] when honors.Contains(c) => $"{honors.IndexOf(c) + 1}z",
            ['5', ('m' or 'p' or 's') and var suit, 'r'] => $"0{suit}",
            [>= '1' and <= '9', 'm' or 'p' or 's'] and var tile => tile,
            _ => throw new FormatException()
        };
    }

    internal static Trigger Parse(JsonElement raw, int? seat = null)
    {
        int actor = raw.TryGetProperty("actor", out var who) ? Seat(who) : seat ?? throw new FormatException();
        if (seat != null && actor != seat) throw new FormatException();
        string kind = raw.GetProperty("type").GetString() switch
        {
            "tsumo" when seat == null => "draw",
            "dahai" => "discard",
            "reach" when seat != null => "riichi",
            "none" when seat != null => "pass",
            "hora" when seat != null => Seat(raw.GetProperty("target")) == actor ? "tsumo" : "ron",
            "daiminkan" when seat != null => "daiminkan",
            ("chi" or "pon" or "ankan" or "kakan") and var k => k,
            _ => throw new FormatException()
        };
        string? tile = null;
        int? target = null;
        bool? cut = null;
        string used = "";
        foreach (var field in raw.EnumerateObject())
        {
            switch (field.Name)
            {
                case "type" or "actor": break;
                case "pai": tile = Code(field.Value); break;
                case "target": target = Seat(field.Value); break;
                case "tsumogiri": cut = field.Value.GetBoolean(); break;
                case "consumed":
                    if (field.Value.GetArrayLength() is < 2 or > 4) throw new FormatException();
                    used = string.Concat(field.Value.EnumerateArray().Select(Code));
                    break;
                default: throw new FormatException();
            }
        }

        // For triggers, exact equality with the validated prefix checks all coordinates.
        // Action.MatchSignature validates action fields, including optional hora and reach fields.
        if (kind == "draw" && tile == null) throw new FormatException();
        return new Trigger(actor, kind, tile, target, cut, used);
    }

    internal string Signature()
    {
        var move = new Dictionary<string, object> { ["kind"] = Kind };
        if (Tile != null) move["tile"] = Tile;
        if (Target != null) move["target"] = Target;
        if (Cut != null) move["tsumogiri"] = Cut;
        if (Used.Length != 0) move["consumed"] = Used.Chunk(2).Select(c => new string(c)).Order(StringComparer.Ordinal);
        return JsonSerializer.Serialize(move);
    }

    internal bool Allows(int self, Move move)
    {
        if (Actor == self)
            return Kind == "draw" ? move.Kind is "discard" or "riichi" or "ankan" or "kakan" or "tsumo" or "pass"
                : Kind is "chi" or "pon" && move.Kind == "discard" && move.Tsumogiri == false;
        if (move.Kind == "pass") return true;
        return move.Target == Actor && (move.Kind == "ron" ||
            Kind == "discard" && move.Kind is "chi" or "pon" or "daiminkan") &&
            (move.Tile == null || (Kind == "ankan"
                ? Used.Chunk(2).Any(c => new string(c) == move.Tile.Code) : Tile == move.Tile.Code));
    }
}
