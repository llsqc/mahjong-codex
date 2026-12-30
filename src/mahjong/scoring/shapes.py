"""Enumerate every concealed partition and every possible winning placement."""
from collections import Counter
from dataclasses import dataclass

from src.domain import Tile

TERMINALS = {0, 8, 9, 17, 18, 26}
WINDS = set(range(27, 31))
DRAGONS = {31, 32, 33}
OUTSIDE = TERMINALS | WINDS | DRAGONS


def index(tile):
    rank, suit = Tile(tile).base
    return "mpsz".index(suit) * 9 + int(rank) - 1


@dataclass(frozen=True)
class Group:
    start: int
    run: bool = False
    exposed: bool = False
    kan: bool = False


def fixed_group(meld):
    tiles = meld["consumed"] if meld["kind"] == "ankan" else (
        *meld["consumed"], meld["tile"])
    return Group(min(map(index, tiles)), meld["kind"] == "chi",
                 meld["kind"] != "ankan", len(tiles) == 4)


def partitions(counts):
    first = min((i for i in counts if counts[i]), default=None)
    if first is None:
        yield ()
        return
    if counts[first] >= 3:
        counts[first] -= 3
        for rest in partitions(counts):
            yield (Group(first), *rest)
        counts[first] += 3
    if first < 27 and first % 9 < 7 and counts[first+1] and counts[first+2]:
        run = range(first, first + 3)
        counts.subtract(run)
        for rest in partitions(counts):
            yield (Group(first, run=True), *rest)
        counts.update(run)


def shapes(hand, fixed, win, tsumo):
    counts = Counter(hand)
    if set(counts) == OUTSIDE:
        yield "kokushi", None, (), counts[win] == 2
    if len(counts) == 7 and all(n == 2 for n in counts.values()):
        yield "pairs", None, (), True
    for eye in sorted(counts):
        if counts[eye] < 2:
            continue
        counts[eye] -= 2
        for groups in partitions(counts):
            if eye == win:
                yield "regular", eye, fixed + groups, True
            for pos, g in enumerate(groups):
                if g.run and g.start <= win <= g.start + 2:
                    # Middle wait or 12 waiting for 3 / 89 waiting for 7.
                    narrow = (win == g.start + 1 or
                              (g.start % 9, win - g.start) in ((0, 2), (6, 0)))
                    yield "regular", eye, fixed + groups, narrow
                elif not g.run and g.start == win:
                    # Ron opens this triplet for fu and concealed-triplet yaku only.
                    marked = (*groups[:pos], Group(win, exposed=not tsumo), *groups[pos+1:])
                    yield "regular", eye, fixed + marked, False
        counts[eye] += 2
