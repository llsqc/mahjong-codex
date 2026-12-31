"""Opt-in, synchronous structural search. No opponent calls, scoring or wall model."""
from collections.abc import Callable, Sequence
from dataclasses import dataclass
from math import isfinite
from time import monotonic

from src.domain import Action, State, Tile
from src.mahjong.defense import visible_counts
from src.mahjong.shanten import calculate
from src.mahjong.ukeire import unseen_counts

from ._distance import make_distance


@dataclass(frozen=True, slots=True)
class Supply:
    base: str
    unseen: int
    # None means alternative identities sharing one count, never additive.
    codes: tuple[tuple[str, int | None], ...]


@dataclass(frozen=True, slots=True)
class Shape:
    discard: str
    shanten: int
    improvements: tuple[Supply, ...]

    @property
    def unseen(self):
        return sum(item.unseen for item in self.improvements)

    @property
    def waits(self):
        """Non-exhausted structural waits by base, irrespective of yaku."""
        return tuple(item.base for item in self.improvements) if self.shanten == 0 else ()


@dataclass(frozen=True, slots=True)
class Branch:
    draw: str
    after_draw: int  # -1 terminates this structural path
    choices: tuple[Shape, ...]  # best first, including ties and inferior choices


@dataclass(frozen=True, slots=True)
class Projection:
    action_id: str
    current: Shape
    branches: tuple[Branch, ...]


@dataclass(frozen=True, slots=True)
class Result:
    status: str
    probes: int
    horizon: int
    projections: tuple[Projection, ...]  # only fully evaluated actions

    @property
    def complete(self):
        return self.status == "complete"


def _inventory(state, reds):
    if reds is not None and (len(reds) != 3 or any(
            type(n) is not int or not 0 <= n <= 4 for n in reds)):
        raise ValueError("red_quota")
    seen = visible_counts(state)
    pool = []
    for base, left in unseen_counts(state).items():
        codes = ((base, left),)
        if base in ("5m", "5p", "5s"):
            red = "0" + base[1]
            if reds is None:
                codes = ((base, None), (red, None))
            else:
                quota = reds["mps".index(base[1])]
                counts = ((base, 4 - quota - seen[base]), (red, quota - seen[red]))
                if any(n < 0 for _, n in counts):
                    raise ValueError("red_quota_conflict")
                codes = tuple(pair for pair in counts if pair[1])
        if left:
            pool.append(Supply(base, left, codes))
    return tuple(pool)


def _consume(pool, item, draw):
    codes = []
    for code, n in item.codes:
        if code == draw and n is not None:
            n -= 1
        if n != 0:
            codes.append((code, n))
    rest = Supply(item.base, item.unseen - 1, tuple(codes))
    return tuple(rest if t == item else t for t in pool if t != item or rest.unseen)


def _remove(hand, tile):
    i = hand.index(tile)
    return hand[:i] + hand[i + 1:]


def _order(shape):
    return shape.shanten, -shape.unseen, -len(shape.improvements), shape.discard


class _Stop(Exception):
    pass


def search(state: State, legal_actions: Sequence[Action], *, max_probes: int = 0,
           deadline: float | None = None, cancelled: Callable[[], bool] = lambda: False,
           clock: Callable[[], float] = monotonic,
           reds: tuple[int, int, int] | None = None,
           on_progress: Callable[[Result], None] | None = None) -> Result:
    """Call off the decision thread. Deadline is absolute monotonic seconds.

    on_progress receives immutable running prefixes on the calling thread.
    Count every shanten query, including local cache hits. Consume trusted
    discard/riichi actions in caller order. With no interruptions to turn
    order, each further own draw requires four remaining wall tiles.
    Unknown remaining assumes two turns. Shapes always show theoretical
    ukeire, even beyond a shortened horizon. No future riichi declarations.
    """
    if type(max_probes) is not int or max_probes < 0:
        raise ValueError("max_probes")
    if deadline is not None and not isfinite(deadline):
        raise ValueError("deadline")
    remaining = getattr(state, "remaining", None)
    horizon = 2 if remaining is None else min(2, remaining // 4)
    probes = 0
    done = []
    groups = state.melds[state.self]
    flags = getattr(state, "riichi", None)
    minimum = make_distance(groups)

    def check():
        if cancelled():
            raise _Stop("cancelled")
        if deadline is not None and clock() >= deadline:
            raise _Stop("timeout")

    def distance(hand):
        nonlocal probes
        check()
        if probes >= max_probes:
            raise _Stop("budget")
        probes += 1
        key = tuple(sorted(bases[t] for t in hand))
        # Validate the initial kept hand via TASK-016 before using the fast path.
        if probes == 1:
            return calculate(key, groups).minimum
        return minimum(key)

    def evaluate(hand, discard, pool):
        kept = _remove(hand, discard)
        before = distance(kept)
        better = tuple(t for t in pool if distance((*kept, t.base)) < before)
        return Shape(discard, before, better)

    def expand(kept, pool, locked):
        for item in pool:
            for draw, _ in item.codes:
                hand = (*kept, draw)
                after = distance(hand)
                choices = []
                if after >= 0 and horizon == 2:
                    rest = _consume(pool, item, draw)
                    for tile in (draw,) if locked else sorted(set(hand)):
                        choices.append(evaluate(hand, tile, rest))
                yield Branch(draw, after, tuple(sorted(choices, key=_order)))

    try:
        check()
        if not max_probes:
            raise _Stop("budget")
        if None in state.hand:
            raise ValueError("unknown_hand")
        pool = _inventory(state, reds)
        bases = {t: Tile(t).base for t in state.hand}
        for item in pool:
            bases.update((code, item.base) for code, _ in item.codes)
            bases[item.base] = item.base
        ids = set()
        for action in legal_actions:
            check()
            if action.id in ids:
                raise ValueError("duplicate_action_id")
            ids.add(action.id)
            if action.kind not in ("discard", "riichi"):
                continue
            state.validate_action(action)
            current = evaluate(state.hand, action.tile, pool)
            kept = _remove(state.hand, action.tile)
            locked = action.kind == "riichi" or (flags and flags[state.self])
            branches = tuple(expand(kept, pool, locked)) if horizon else ()
            check()
            done.append(Projection(action.id, current, branches))
            if on_progress is not None:
                on_progress(Result("running", probes, horizon, tuple(done)))
        check()
    except _Stop as stop:
        return Result(str(stop), probes, horizon, tuple(done))
    return Result("complete", probes, horizon, tuple(done))
