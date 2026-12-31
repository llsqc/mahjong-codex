using System.Collections.Immutable;
using System.Text.Json;
using static MahjongCodex.Domain.Check;

namespace MahjongCodex.Domain;

public sealed class Move
{
    public string Kind { get; }
    public Tile? Tile { get; }
    public int? Target { get; }
    public bool? Tsumogiri { get; }
    public ImmutableArray<Tile> Consumed { get; }
    internal bool IsCall => Kind is "chi" or "pon" or "daiminkan";
    internal bool IsMeld => IsCall || Kind is "ankan" or "kakan";

    internal Move(JsonElement data, bool meld = false, bool action = false, string? eventKind = null,
        bool signature = false)
    {
        Kind = eventKind ?? data.Get("kind").Label();
        var header = eventKind != null ? "" : action ? "id kind " : "kind ";
        Require(!meld || IsMeld, "meld");
        var fields = Kind switch
        {
            "riichi" when signature && data.Get("tsumogiri").ValueKind == JsonValueKind.Undefined => "tile",
            "discard" or "riichi" => "tile tsumogiri",
            "chi" or "pon" or "daiminkan" => "tile consumed target",
            "ankan" => "consumed",
            "kakan" => meld ? "tile consumed target" : "tile consumed",
            "ron" or "tsumo" => "target",
            "pass" => "",
            _ => throw new ContractException("kind")
        };
        data.Fields(header + fields, Kind is "ron" or "tsumo" ? "tile" : "");
        if (data.TryGetProperty("tile", out var tile)) Tile = new(tile.Label());
        if (data.TryGetProperty("target", out var target)) Target = target.Int(0, 3);
        if (data.TryGetProperty("tsumogiri", out var flag)) Tsumogiri = flag.Flag();
        Consumed = [];
        if (!IsMeld) return;

        int count = Kind switch { "chi" or "pon" => 2, "ankan" => 4, _ => 3 };
        Consumed = data.Get("consumed").Items(count).Select(t => new Tile(t.Label())).ToImmutableArray();
        var group = Consumed.Select(t => t.Base).ToList();
        if (Tile != null) group.Add(Tile.Base);
        if (Kind == "chi")
        {
            group.Sort(StringComparer.Ordinal);
            var first = group[0];
            Require(first[1] != 'z' && group.Select((t, i) =>
                t[1] == first[1] && t[0] == first[0] + i).All(x => x), "sequence");
        }
        else Require(group.Distinct().Count() == 1, "group");
    }

    internal void ValidateActor(int actor)
    {
        if (Target.HasValue) Require((Target == actor) == (Kind == "tsumo"), "target");
        if (Kind == "chi") Require(Target == (actor + 3) % 4, "chi_target");
    }

    internal static string GroupKey(IEnumerable<Tile> tiles) =>
        string.Concat(tiles.Select(t => t.Code).Order(StringComparer.Ordinal));

    internal (string, int?, Tile?, bool?, string) Key => (Kind, Target, Tile, Tsumogiri, GroupKey(Consumed));
}

public sealed class Action : V1Value
{
    public string Id { get; }
    public Move Move { get; }
    public string Kind => Move.Kind;
    internal Action(JsonElement data) : base(data)
    {
        Id = data.Get("id").Label();
        Move = new(data, action: true);
    }

    public static Action FromJson(string json) => new(Parse(json));

    public static Action MatchSignature(string json, IEnumerable<Action> legal)
    {
        var signature = new Move(Parse(json), signature: true);
        var matches = legal.Where(a => a.Kind == signature.Kind && a.Move.Target == signature.Target &&
            (signature.Tile == null || signature.Tile == a.Move.Tile) &&
            (signature.Tsumogiri == null || signature.Tsumogiri == a.Move.Tsumogiri) &&
            Move.GroupKey(signature.Consumed) == Move.GroupKey(a.Move.Consumed)).Take(2).ToArray();
        Require(matches.Length == 1, "ambiguous_or_missing");
        return matches[0];
    }
}

public sealed class Event : V1Value
{
    public string MatchId { get; }
    public string HandId { get; }
    public int Seq { get; }
    public int Actor { get; }
    public string Kind { get; }
    public Tile? Draw { get; }
    public Move? Move { get; }

    public static Event FromJson(string json) => new(Parse(json));
    private Event(JsonElement data) : base(data)
    {
        data.Fields("match_id hand_id seq actor kind payload");
        MatchId = data.Get("match_id").Label();
        HandId = data.Get("hand_id").Label();
        Seq = data.Get("seq").Int(0);
        Actor = data.Get("actor").Int(0, 3);
        Kind = data.Get("kind").Label();
        var payload = data.Get("payload");
        if (Kind == "draw")
        {
            payload.Fields("tile");
            Draw = Tile.Optional(payload.Get("tile"));
        }
        else
        {
            Move = new(payload, eventKind: Kind);
            Move.ValidateActor(Actor);
        }
    }

    public static ImmutableArray<Event> Prefix(IEnumerable<Event> events, int self)
    {
        Require(self is >= 0 and <= 3, "seat");
        var result = events.ToImmutableArray();
        Event? previous = null;
        foreach (var e in result)
        {
            Require(e.Actor == self || e.Draw == null, "private_draw");
            Require(previous == null || (previous.MatchId == e.MatchId && previous.HandId == e.HandId &&
                previous.Seq + 1L == e.Seq), "event_order");
            previous = e;
        }
        return result;
    }
}
