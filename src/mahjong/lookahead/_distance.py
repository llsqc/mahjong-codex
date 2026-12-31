"""Factor TASK-016's regular-hand DP into two reusable half-hand tables."""
from functools import lru_cache

from src.domain import Tile
from src.mahjong.shanten import _INDEX, _ORPHANS, _suit


def make_distance(groups):
    # Groups and tile limits were validated by State. The unseen pool
    # excludes all held and fixed tiles, including previous discards.
    needed = 4 - len(groups)
    fixed = [0] * 34
    for group in groups:
        tiles = group["consumed"]
        if group["kind"] != "ankan":
            tiles = (*tiles, group["tile"])
        for tile in tiles:
            fixed[_INDEX[Tile(tile).base]] += 1
    limits = tuple(tuple(fixed[i:i + 9]) for i in range(0, 34, 9))

    @lru_cache(4096)
    def half(offset, counts):
        left = _suit(counts[:9], limits[offset])
        right = _suit(counts[9:], limits[offset + 1])
        table = [15] * (2 * (needed + 1))
        for m, p, cost in left:
            for n, q, more in right:
                if m + n <= needed and p + q <= 1:
                    index = 2 * (m + n) + p + q
                    table[index] = min(table[index], cost + more)
        return tuple(table)

    @lru_cache(32768)
    def distance(hand):
        if len(hand) not in (3 * needed + 1, 3 * needed + 2):
            raise ValueError("hand_size")
        counts = [0] * 34
        for tile in hand:
            counts[_INDEX[tile]] += 1
        a = half(0, tuple(counts[:18]))
        b = half(2, tuple(counts[18:]))
        # Complementary indices sum to (needed melds, exactly one pair).
        regular = min(x + y for x, y in zip(a, reversed(b))) - 1
        if groups:
            return regular
        distinct = 34 - counts.count(0)
        seven = 6 - (distinct - counts.count(1)) + max(0, 7 - distinct)
        orphans = [counts[i] for i in _ORPHANS]
        return min(regular, seven, orphans.count(0) - int(max(orphans) >= 2))

    return distance
