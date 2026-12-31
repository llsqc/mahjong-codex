using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using MahjongCodex.Domain;
using MahjongCodex.Tiles;
using Action = MahjongCodex.Domain.Action;
using static MahjongCodex.Scoring.Shapes;

namespace MahjongCodex.Scoring;

public sealed record ActionRules(string Profile, string Kuikae, string RiichiKan,
    int RiichiMinRemaining = 4, int RiichiMinScore = 1000);

public sealed partial class Rules(ActionRules? settings = null) : IRules
{
    private readonly ActionRules room = settings ?? new("web", "strict", "waits");
    private readonly TileMath math = new();
    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    private sealed record Choice(string Kind, Tile? Tile = null, int? Target = null,
        bool? Drawn = null, Tile[]? Used = null)
    {
        internal Action Build(string id) => Action.FromJson(JsonSerializer.Serialize(new
        {
            id, kind = Kind, tile = Tile?.Code, target = Target, tsumogiri = Drawn,
            consumed = Used?.Select(t => t.Code)
        }, Json));
    }

    private HashSet<string> Waits(ImmutableArray<Tile> hand, int count, IEnumerable<Tile> reserved)
    {
        HashSet<string> waits = [];
        if (math.Calculate(hand, count).Minimum != 0) return waits;
        var owned = hand.Concat(reserved).CountBy(t => t.Base).ToDictionary();
        for (int i = 0; i < 34; i++)
        {
            var tile = new Tile($"{i % 9 + 1}{"mpsz"[i / 9]}");
            if (owned.GetValueOrDefault(tile.Base) < 4 && math.Calculate(hand.Add(tile), count).Minimum == -1)
                waits.Add(tile.Base);
        }
        return waits;
    }

    private bool Forbidden(Tile discard, Tile called, IEnumerable<Tile> used, string kind)
    {
        if (room.Kuikae == "off") return false;
        if (called.Base == discard.Base) return true;
        if (room.Kuikae != "strict" || kind != "chi" || called.Code[1] != discard.Code[1]) return false;
        var ranks = used.Select(t => t.Base[0]).Order().ToArray();
        return ranks[1] == ranks[0] + 1 && discard.Base[0] ==
            (called.Base[0] < ranks[0] ? ranks[1] + 1 : ranks[0] - 1);
    }

    private static IEnumerable<Tile[]> Combinations(Tile[] tiles, int size, int start = 0)
    {
        if (size == 0) { yield return []; yield break; }
        for (int i = start; i <= tiles.Length - size; i++)
        {
            if (i > start && tiles[i] == tiles[i - 1]) continue;
            foreach (var tail in Combinations(tiles, size - 1, i + 1)) yield return [tiles[i], .. tail];
        }
    }

    private IEnumerable<Choice> Calls(ImmutableArray<Tile> hand, ActionWindow window, int self, bool kan)
    {
        var called = window.Tile!;
        var sorted = hand.OrderBy(t => t.Code, StringComparer.Ordinal).ToArray();
        for (int size = 2; size <= (kan ? 3 : 2); size++)
        foreach (var used in Combinations(sorted, size))
        {
            string kind;
            if (used.All(t => t.Base == called.Base)) kind = size == 2 ? "pon" : "daiminkan";
            else
            {
                if (size != 2 || window.Target != (self + 3) % 4 || called.Code[1] == 'z' ||
                    used.Any(t => t.Code[1] != called.Code[1])) continue;
                var ranks = used.Append(called).Select(t => t.Base[0]).Order().ToArray();
                if (ranks[1] != ranks[0] + 1 || ranks[2] != ranks[0] + 2) continue;
                kind = "chi";
            }
            if (size == 3 || hand.RemoveRange(used).Any(t => !Forbidden(t, called, used, kind)))
                yield return new(kind, called, window.Target, Used: used);
        }
    }

    private IEnumerable<Choice> Kans(State s, ImmutableArray<Tile> hand, bool locked)
    {
        var groups = s.Melds[s.Self];
        foreach (var group in hand.GroupBy(t => t.Base).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var used = group.OrderBy(t => t.Code, StringComparer.Ordinal).ToArray();
            if (used.Length == 4)
            {
                if (locked)
                {
                    if (room.RiichiKan == "off" || group.Key != s.Draw!.Base) continue;
                    var reserved = groups.SelectMany(Physical);
                    var before = Waits(hand.Remove(s.Draw), groups.Length, reserved);
                    if (before.Count == 0 || !before.SetEquals(Waits(hand.RemoveRange(used),
                            groups.Length + 1, reserved.Concat(used)))) continue;
                }
                yield return new("ankan", Used: used);
            }
            else if (!locked)
                foreach (var pon in groups.Where(g => g.Kind == "pon" && g.Tile!.Base == group.Key))
                    yield return new("kakan", used[0], Used: Physical(pon).OrderBy(t => t.Code, StringComparer.Ordinal).ToArray());
        }
    }

    private IEnumerable<Choice> Discards(State s, ImmutableArray<Tile> hand, bool locked, HashSet<string> reasons)
    {
        var groups = s.Melds[s.Self];
        bool declare = !locked && groups.All(g => g.Kind == "ankan") && s.Remaining >= room.RiichiMinRemaining;
        foreach (var group in hand.GroupBy(t => t).OrderBy(g => g.Key.Code, StringComparer.Ordinal))
        {
            var t = group.Key;
            if (s.Draw == null && Forbidden(t, groups[^1].Tile!, groups[^1].Consumed, groups[^1].Kind)) continue;
            bool ready = declare && Waits(hand.Remove(t), groups.Length, groups.SelectMany(Physical)).Count > 0;
            foreach (bool drawn in new[] { true, false })
            {
                if (drawn ? t != s.Draw : locked || group.Count() <= (t == s.Draw ? 1 : 0)) continue;
                yield return new("discard", t, Drawn: drawn);
                if (!ready) continue;
                if (s.Scores[s.Self] == null) reasons.Add("score");
                else if (s.Scores[s.Self] >= room.RiichiMinScore) yield return new("riichi", t, Drawn: drawn);
            }
        }
    }
}
