using System.Collections.Immutable;
using MahjongCodex.Domain;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Tiles;

public sealed class TileMath : ITileMath
{
    // Domain.Shanten uses non-nullable integers and takes the minimum of all three.
    public const int Unavailable = int.MaxValue;
    private readonly Regular regular = new();
    private static readonly Tile[] Bases = Enumerable.Range(0, 34)
        .Select(i => new Tile($"{i % 9 + 1}{"mpsz"[i / 9]}")).ToArray();

    private static int Index(Tile tile)
    {
        var code = tile.Base;
        return "mpsz".IndexOf(code[1]) * 9 + code[0] - '1';
    }

    private static int[] Counts(IEnumerable<Tile?> tiles)
    {
        var counts = new int[34];
        foreach (var tile in tiles)
        {
            if (tile is null) throw new ContractException("unknown_hand");
            if (++counts[Index(tile)] > 4) throw new ContractException("tile_count");
        }
        return counts;
    }

    // The count-only port cannot reserve specific meld tiles. Prefer the snapshot when available.
    public Shanten Calculate(ImmutableArray<Tile> hand, int meldCount)
    {
        if (hand.IsDefault || meldCount is < 0 or > 4 || hand.Length + 3 * meldCount is not (13 or 14))
            throw new ContractException("hand_size");
        return Evaluate(Counts(hand), new int[34], meldCount);
    }

    public Shanten Calculate(State state) =>
        Evaluate(Counts(state.Hand), Counts(GroupTiles(state.Melds[state.Self])), state.Melds[state.Self].Length);

    private Shanten Evaluate(int[] hand, int[] reserved, int meldCount)
    {
        int normal = regular.Calculate(hand, reserved, 4 - meldCount);
        if (meldCount != 0) return new(normal, Unavailable, Unavailable);

        int distinct = 0, pairs = 0, orphans = 0, orphanPair = 0;
        for (int i = 0; i < 34; i++)
        {
            if (hand[i] == 0) continue;
            distinct++;
            if (hand[i] >= 2) pairs++;
            if (i < 27 && i % 9 is not (0 or 8)) continue;
            orphans++;
            if (hand[i] >= 2) orphanPair = 1;
        }
        return new(normal, 6 - pairs + Math.Max(0, 7 - distinct), 13 - orphans - orphanPair);
    }

    private static IEnumerable<Tile> GroupTiles(IEnumerable<Move> groups)
    {
        foreach (var group in groups)
        {
            foreach (var tile in group.Consumed) yield return tile;
            if (group.Tile != null) yield return group.Tile;
        }
    }

    private static IEnumerable<Tile> Visible(State state) =>
        state.Hand.Concat(state.DoraIndicators).OfType<Tile>()
            .Concat(state.Discards.SelectMany(r => r).Where(d => d.CalledBy == null).Select(d => d.Tile))
            .Concat(GroupTiles(state.Melds.SelectMany(g => g)));

    public static ImmutableDictionary<string, int> VisibleCounts(State state)
    {
        var counts = Counts(Visible(state));
        return Bases.ToImmutableDictionary(t => t.Code, t => counts[Index(t)]);
    }

    public Efficiency Ukeire(State state)
    {
        if (state.EffectiveCount != 13) throw new ContractException("hand_size");
        var groups = state.Melds[state.Self];
        return Improvements(Counts(state.Hand), Counts(GroupTiles(groups)), groups.Length, Counts(Visible(state)));
    }

    private Efficiency Improvements(int[] hand, int[] reserved, int meldCount, int[] visible)
    {
        var before = Evaluate(hand, reserved, meldCount);
        var results = ImmutableArray.CreateBuilder<(Tile, int)>();
        for (int i = 0; i < 34; i++)
        {
            if (visible[i] == 4) continue;
            hand[i]++;
            if (Evaluate(hand, reserved, meldCount).Minimum < before.Minimum)
                results.Add((Bases[i], 4 - visible[i]));
            hand[i]--;
        }
        return new(before, results.ToImmutable());
    }

    public ImmutableDictionary<string, Efficiency> ForDiscards(State state, IEnumerable<Action> legalActions)
    {
        var ids = new HashSet<string>();
        var results = ImmutableDictionary.CreateBuilder<string, Efficiency>();
        var byBase = new Dictionary<int, Efficiency>();
        var groups = state.Melds[state.Self];
        var reserved = Counts(GroupTiles(groups));
        var visible = Counts(Visible(state)); // Moving a tile to the river preserves visibility.
        int[]? hand = null;
        foreach (var action in legalActions)
        {
            if (!ids.Add(action.Id)) throw new ContractException("duplicate_action_id");
            if (action.Kind is not ("discard" or "riichi")) continue;
            hand ??= Counts(state.Hand);
            state.ValidateAction(action);
            int index = Index(action.Move.Tile!);
            if (!byBase.TryGetValue(index, out var result))
            {
                hand[index]--;
                result = Improvements(hand, reserved, groups.Length, visible);
                hand[index]++;
                byBase.Add(index, result);
            }
            results.Add(action.Id, result);
        }
        return results.ToImmutable();
    }

    // Physical draw candidates in m/p/s/z order, with each red five after its ordinary five.
    public static ImmutableArray<Tile> Draws(State state, IReadOnlyList<int>? reds = null)
    {
        if (state.EffectiveCount != 13) throw new ContractException("pre_draw_required");
        if (state.Hand.Contains(null)) throw new ContractException("unknown_hand");
        if (reds != null && (reds.Count != 3 || reds.Any(n => n is < 0 or > 4)))
            throw new ContractException("red_quota");
        var visible = Visible(state).ToArray();
        var counts = Counts(visible);
        var result = ImmutableArray.CreateBuilder<Tile>();
        for (int i = 0; i < 34; i++)
        {
            var tile = Bases[i];
            if (i >= 27 || i % 9 != 4)
            {
                if (counts[i] < 4) result.Add(tile);
                continue;
            }
            var red = new Tile("0" + tile.Code[1]);
            if (reds == null)
            {
                if (counts[i] < 4) { result.Add(tile); result.Add(red); }
                continue;
            }
            int quota = reds[i / 9];
            int seenRed = visible.Count(t => t == red);
            int seenNormal = counts[i] - seenRed;
            if (seenRed > quota || seenNormal > 4 - quota) throw new ContractException("red_quota_conflict");
            if (seenNormal < 4 - quota) result.Add(tile);
            if (seenRed < quota) result.Add(red);
        }
        return state.Remaining == 0 ? [] : result.ToImmutable();
    }
}
