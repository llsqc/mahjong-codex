"""Exact four-player shanten. Count only own tiles, including fixed groups."""
from collections.abc import Iterable, Mapping
from dataclasses import dataclass
from functools import lru_cache

from src.domain import State, Tile
from src.domain.state import MELDS, validate_move

_INDEX = {f"{i % 9 + 1}{'mpsz'[i // 9]}": i for i in range(34)}
_ORPHANS = (0, 8, 9, 17, 18, 26, *range(27, 34))


@dataclass(frozen=True, slots=True)
class Shanten:
    regular: int
    chiitoitsu: int | None
    kokushi: int | None

    @property
    def minimum(self) -> int:
        return min(n for n in (self.regular, self.chiitoitsu, self.kokushi)
                   if n is not None)


@lru_cache(maxsize=8192)
def _suit(hand: tuple[int, ...], fixed: tuple[int, ...]):
    """Minimum missing tiles for each (melds, pair) in one suit or honors."""
    # Two carry counts record tiles already required at this and the next
    # rank by sequences started earlier. Every target is generated in order.
    costs = {(0, 0, 0, 0): 0}
    for rank, held in enumerate(hand):
        following = {}
        for (melds, pair, here, ahead), cost in costs.items():
            space = 4 - fixed[rank] - here
            if space < 0:
                continue
            for eye in range(min(1 - pair, space // 2) + 1):
                for triplet in range(min(4 - melds, (space - 2 * eye) // 3) + 1):
                    used = 2 * eye + 3 * triplet
                    limit = min(4 - melds - triplet, space - used)
                    for runs in range(limit + 1 if len(hand) == 9 and rank < 7 else 1):
                        key = melds + triplet + runs, pair + eye, ahead + runs, runs
                        missing = cost + max(0, here + used + runs - held)
                        if missing < following.get(key, 15):
                            following[key] = missing
        costs = following
    return tuple((m, p, cost) for (m, p, _, _), cost in costs.items())


def _regular(hand, fixed, needed):
    costs = {(0, 0): 0}
    for start in (0, 9, 18, 27):
        options = _suit(tuple(hand[start:start + 9]), tuple(fixed[start:start + 9]))
        combined = {}
        for (m, p), cost in costs.items():
            for sets, eye, missing in options:
                key = m + sets, p + eye
                if key[0] <= needed and key[1] <= 1:
                    combined[key] = min(combined.get(key, 15), cost + missing)
        costs = combined
    # One missing tile means tenpai, zero means a complete hand.
    return costs[needed, 1] - 1


def calculate(hand: Iterable[str], melds: Iterable[Mapping] = ()) -> Shanten:
    """Include the draw once in hand. Pass own v1 snapshot groups separately."""
    counts = [0] * 34
    fixed = [0] * 34
    for code in hand:
        counts[_INDEX[Tile(code).base]] += 1
    groups = tuple(melds)
    if len(groups) > 4 or sum(counts) + 3 * len(groups) not in (13, 14):
        raise ValueError("hand_size")
    for group in groups:
        if not isinstance(group, Mapping) or group.get("kind") not in MELDS:
            raise ValueError("meld")
        data = dict(group)
        if isinstance(data.get("consumed"), tuple):
            data["consumed"] = list(data["consumed"])
        validate_move(data, meld=True)
        tiles = data["consumed"]
        if data["kind"] != "ankan":
            tiles = [*tiles, data["tile"]]
        for code in tiles:
            fixed[_INDEX[Tile(code).base]] += 1
    if any(a + b > 4 for a, b in zip(counts, fixed)):
        raise ValueError("tile_count")

    regular = _regular(counts, fixed, 4 - len(groups))
    if groups:
        return Shanten(regular, None, None)
    distinct = sum(n > 0 for n in counts)
    pairs = sum(n >= 2 for n in counts)
    seven = 6 - pairs + max(0, 7 - distinct)
    terminals = [counts[i] for i in _ORPHANS]
    orphans = 13 - sum(n > 0 for n in terminals) - int(max(terminals) >= 2)
    return Shanten(regular, seven, orphans)


def from_state(state: State) -> Shanten:
    """Reject unknown hand slots. Other players and discards affect ukeire only."""
    return calculate(state.hand, state.melds[state.self])
