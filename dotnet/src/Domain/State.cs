using System.Collections.Immutable;
using System.Text.Json;
using static MahjongCodex.Domain.Check;

namespace MahjongCodex.Domain;

public sealed record Discard(Tile Tile, int? CalledBy, bool? Tsumogiri)
{
    internal static Discard Read(JsonElement entry)
    {
        if (entry.ValueKind == JsonValueKind.String) return new(new(entry.Label()), null, null);
        entry.Fields("tile", "called_by tsumogiri");
        var caller = entry.Get("called_by");
        var flag = entry.Get("tsumogiri");
        return new(new(entry.Get("tile").Label()), caller.Missing() ? null : caller.Int(0, 3),
            flag.Missing() ? null : flag.Flag());
    }
}

public sealed class State : V1Value
{
    public string MatchFormat { get; }
    public string? RoundWind { get; }
    public int? RoundNumber { get; }
    public int? Honba { get; }
    public int? Sticks { get; }
    public int Self { get; }
    public int? Dealer { get; }
    public ImmutableArray<int?> Scores { get; }
    public ImmutableArray<Tile?> Hand { get; }
    public Tile? Draw { get; }
    public ImmutableArray<ImmutableArray<Discard>> Discards { get; }
    public ImmutableArray<ImmutableArray<Move>> Melds { get; }
    public ImmutableArray<Tile?> DoraIndicators { get; }
    public ImmutableArray<bool?>? Riichi { get; }
    public int? Remaining { get; }
    public string? RuleProfile { get; }
    public bool? HistoryComplete { get; }
    public int EffectiveCount => Hand.Length + 3 * Melds[Self].Length;

    public static State FromJson(string json) => new(Parse(json));

    internal State(JsonElement data) : base(data)
    {
        data.Fields("match_format round_wind round_number honba sticks self dealer scores hand draw discards melds dora_indicators",
            "riichi remaining rule_profile history_complete");
        int? Number(string key, int max = int.MaxValue, int min = 0) =>
            data.Get(key).Missing() ? null : data.Get(key).Int(min, max);

        MatchFormat = data.Get("match_format").Label();
        Require(MatchFormat is "east_only" or "hanchan" or "unknown", "format");
        RoundWind = data.Get("round_wind").Missing() ? null : data.Get("round_wind").Label();
        Require(RoundWind is null or "E" or "S" or "W" or "N", "wind");
        RoundNumber = Number("round_number", 4, 1);
        Honba = Number("honba");
        Sticks = Number("sticks");
        Self = data.Get("self").Int(0, 3);
        Dealer = Number("dealer", 3);
        Scores = data.Get("scores").Items(4).Select(x => x.Missing() ? (int?)null : x.Int()).ToImmutableArray();
        Remaining = Number("remaining", 70);
        if (!data.Get("riichi").Missing())
            Riichi = data.Get("riichi").Items(4).Select(x => x.Missing() ? (bool?)null : x.Flag()).ToImmutableArray();
        if (!data.Get("history_complete").Missing()) HistoryComplete = data.Get("history_complete").Flag();
        if (!data.Get("rule_profile").Missing()) RuleProfile = data.Get("rule_profile").Label();

        Hand = data.Get("hand").Items().Select(Tile.Optional).ToImmutableArray();
        Draw = Tile.Optional(data.Get("draw"));
        DoraIndicators = data.Get("dora_indicators").Items().Select(Tile.Optional).ToImmutableArray();
        Require(DoraIndicators.Length <= 5, "dora");
        Discards = data.Get("discards").Items(4)
            .Select(r => r.Items().Select(Discard.Read).ToImmutableArray()).ToImmutableArray();
        Melds = data.Get("melds").Items(4)
            .Select(r => r.Items().Select(g => new Move(g, meld: true)).ToImmutableArray()).ToImmutableArray();
        Require(EffectiveCount is 13 or 14, "hand_size");
        Require(Draw == null || EffectiveCount == 14 && Hand.Contains(Draw), "draw");
        ValidateVisible();
    }

    private void ValidateVisible()
    {
        var visible = Hand.Concat(DoraIndicators).OfType<Tile>().ToList();
        var called = new List<(int From, int By, Tile Tile)>();
        for (int actor = 0; actor < 4; actor++)
        {
            foreach (var d in Discards[actor])
            {
                if (d.CalledBy is int caller)
                {
                    Require(actor != caller, "caller");
                    called.Add((actor, caller, d.Tile));
                }
                else visible.Add(d.Tile);
            }
        }
        for (int actor = 0; actor < 4; actor++)
        {
            Require(Melds[actor].Length <= 4, "meld_count");
            foreach (var m in Melds[actor])
            {
                m.ValidateActor(actor);
                visible.AddRange(m.Consumed);
                if (m.Tile == null) continue;
                visible.Add(m.Tile);
                // Kakan's added tile is separate from the tile called in the original pon.
                bool matched = m.Kind == "kakan"
                    ? m.Consumed.OrderBy(t => t.Code, StringComparer.Ordinal)
                        .Any(t => called.Remove((m.Target!.Value, actor, t)))
                    : called.Remove((m.Target!.Value, actor, m.Tile));
                Require(matched || HistoryComplete != true, "calls");
            }
        }
        Require(called.Count == 0, "calls");
        Require(visible.GroupBy(t => t.Base).All(g => g.Count() <= 4), "tile_count");
    }

    public void ValidateAction(Action action)
    {
        var m = action.Move;
        m.ValidateActor(Self);
        if (m.Kind == "pass") return;
        Require((EffectiveCount == 14) == (m.Kind is "discard" or "riichi" or "ankan" or "kakan" or "tsumo"),
            "action_phase");
        if (m.IsCall)
        {
            var last = Discards[m.Target!.Value].LastOrDefault();
            Require(last != null && last.CalledBy == null && last.Tile == m.Tile, "incoming_tile");
        }
        var hand = Hand.ToList();
        switch (m.Kind)
        {
            case "discard":
            case "riichi":
                Require(m.Kind != "riichi" || Melds[Self].All(g => g.Kind == "ankan"), "open_riichi");
                if (m.Tsumogiri == true) Require(m.Tile == Draw, "draw_discard");
                else
                {
                    if (Draw != null) hand.Remove(Draw);
                    Require(hand.Contains(m.Tile), "hand_discard");
                }
                break;
            case "tsumo":
                Require(Draw != null && (m.Tile == null || m.Tile == Draw), "tsumo");
                break;
            case "kakan":
                Require(hand.Contains(m.Tile) && Melds[Self].Any(g => g.Kind == "pon" &&
                    Move.GroupKey(g.Consumed.Append(g.Tile!)) == Move.GroupKey(m.Consumed)), "pon_required");
                break;
            default:
                Require(m.Consumed.All(hand.Remove), "consumed");
                break;
        }
    }
}
