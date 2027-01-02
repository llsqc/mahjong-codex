"""One-draw improvement counts from a validated v1 snapshot."""
from collections import Counter
from collections.abc import Iterable, Iterator
from dataclasses import dataclass

from src.domain import Action, State, Tile
from src.mahjong.shanten import Shanten, calculate

_BASES = tuple(f"{i % 9 + 1}{'mpsz'[i // 9]}" for i in range(34))


def _visible(state: State) -> Iterator[str | None]:
    yield from state.hand  # draw is already here
    yield from state.dora_indicators
    for river in state.discards:
        for entry in river:
            if isinstance(entry, str):
                yield entry
            elif entry.get("called_by") is None:
                yield entry["tile"]
    for groups in state.melds:
        for group in groups:
            yield from group["consumed"]
            if group["kind"] != "ankan":
                # For kakan this is the added tile, consumed is the entire pon.
                yield group["tile"]


def visible_counts(state: State) -> dict[str, int]:
    """All 34 base counts. Unknown slots contribute nothing."""
    counts = Counter(Tile(t).base for t in _visible(state) if t is not None)
    return {tile: counts[tile] for tile in _BASES}


def unseen_counts(state: State) -> dict[str, int]:
    """Upper bounds from known tiles, including copies outside the live wall."""
    return {tile: 4 - n for tile, n in visible_counts(state).items()}


@dataclass(frozen=True, slots=True)
class Ukeire:
    shanten: Shanten
    improvements: tuple[tuple[str, int], ...]  # (base tile, positive unseen count)

    @property
    def total_unseen(self) -> int:
        return sum(n for _, n in self.improvements)


def _evaluate(hand, groups, unseen):
    before = calculate(hand, groups)
    improvements = tuple(
        (tile, n) for tile, n in unseen.items()
        if n and calculate((*hand, tile), groups).minimum < before.minimum
    )
    return Ukeire(before, improvements)


def from_state(state: State) -> Ukeire:
    """Evaluate an effective 13-tile hand before drawing."""
    groups = state.melds[state.self]
    if len(state.hand) + 3 * len(groups) != 13:
        raise ValueError("hand_size")
    if None in state.hand:
        raise ValueError("unknown_hand")
    return _evaluate(state.hand, groups, unseen_counts(state))


def for_discards(state: State, legal_actions: Iterable[Action]) -> dict[str, Ukeire]:
    """Index discard and riichi results by ID. Caller supplies rule-legal actions."""
    results = {}
    by_base = {}
    ids = set()
    groups = state.melds[state.self]
    # Moving a tile to the river never changes the visible inventory.
    unseen = unseen_counts(state)
    for action in legal_actions:
        if action.id in ids:
            raise ValueError("duplicate_action_id")
        ids.add(action.id)
        if action.kind not in ("discard", "riichi"):
            continue
        if None in state.hand:
            raise ValueError("unknown_hand")
        state.validate_action(action)
        base = Tile(action.tile).base
        if base not in by_base:
            hand = list(state.hand)
            hand.remove(action.tile)
            by_base[base] = _evaluate(hand, groups, unseen)
        results[action.id] = by_base[base]
    return results
