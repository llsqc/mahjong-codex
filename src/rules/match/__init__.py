"""Four-player hand boundaries. State scores include payments except the pot."""
from dataclasses import dataclass

from src.domain import State

_WINDS = "ESWN"
_LAST = {"east_only": 3, "hanchan": 7}


@dataclass(frozen=True)
class Rules:
    """Supply confirmed room parameters only. None always means unknown."""
    target: int | None = None
    extra_rounds: int | None = None  # additional numbered hands, excluding repeats
    bust: str | None = None  # negative, nonpositive, off
    repeat_win: bool | None = None
    repeat_draw: str | None = None  # tenpai, always, never
    repeat_abort: bool | None = None
    win_stop: bool | None = None  # leading dealer at target in scheduled last
    draw_stop: bool | None = None
    sudden_death: bool | None = None  # target ends extension even on repeat
    hard_cap: bool | None = None  # final extra hand overrides repeat
    final_pot: str | None = None  # leader, unclaimed
    tie_order: tuple[int, ...] | None = None  # highest priority first


@dataclass(frozen=True)
class Outcome:
    kind: str  # win, draw (exhaustive), abort
    winner: int | None = None  # single winner
    dealer_tenpai: bool | None = None


@dataclass(frozen=True)
class NextHand:
    round_wind: str
    round_number: int
    dealer: int
    honba: int


@dataclass(frozen=True)
class Transition:
    action: str  # unknown, end, repeat, advance, extend
    reason: str
    scores: tuple[int, ...] | None = None
    sticks: int | None = None
    ranking: tuple[int, ...] | None = None
    next_hand: NextHand | None = None


def _index(state: State) -> int | None:
    if state.round_wind is None or state.round_number is None:
        return None
    return _WINDS.index(state.round_wind) * 4 + state.round_number - 1


def phase(state: State) -> str:
    """Calendar only. 'last' does not imply the match will end."""
    index = _index(state)
    last = _LAST.get(state.match_format)
    if index is None or last is None:
        return "unknown"
    if index < last:
        return "regular"
    return "last" if index == last else "extension"


def _valid(r: Rules, last: int) -> bool:
    order = r.tie_order
    return (
        type(r.target) is int
        and type(r.extra_rounds) is int and 0 <= r.extra_rounds < 16 - last
        and r.bust in ("negative", "nonpositive", "off")
        and r.repeat_draw in ("tenpai", "always", "never")
        and r.final_pot in ("leader", "unclaimed")
        and all(type(flag) is bool for flag in (
            r.repeat_win, r.repeat_abort, r.win_stop, r.draw_stop,
            r.sudden_death, r.hard_cap))
        and isinstance(order, tuple) and all(type(i) is int for i in order)
        and sorted(order) == [0, 1, 2, 3]
    )


def _repeat(state: State, result: Outcome, rules: Rules) -> bool | None:
    if result.kind == "win":
        if (type(result.winner) is not int or result.winner not in range(4)
                or result.dealer_tenpai is not None):
            return None
        return result.winner == state.dealer and rules.repeat_win
    if result.winner is not None:
        return None
    if result.kind == "abort" and result.dealer_tenpai is None:
        return rules.repeat_abort
    if result.kind == "draw":
        ready = result.dealer_tenpai
        if ready is not None and type(ready) is not bool:
            return None
        return ready if rules.repeat_draw == "tenpai" else rules.repeat_draw == "always"
    return None


def _end_reason(r: Rules, kind: str, offset: int, repeat: bool,
                scores: list[int], leader: int, dealer: int) -> str | None:
    if ((r.bust == "negative" and min(scores) < 0)
            or (r.bust == "nonpositive" and min(scores) <= 0)):
        return "bust"
    if offset < 0:
        return None
    reached = scores[leader] >= r.target
    if offset > 0 and offset == r.extra_rounds and r.hard_cap:
        return "extension_limit"
    if repeat:
        if offset > 0 and r.sudden_death and reached:
            return "target"
        stop = (kind == "win" and r.win_stop) or (kind == "draw" and r.draw_stop)
        if offset == 0 and stop and reached and dealer == leader:
            return "dealer_stop"
        return None
    if reached:
        return "target"
    if offset == r.extra_rounds:
        return "extension_limit" if offset else "no_extension"
    return None


def resolve(state: State, result: Outcome | None, rules: Rules | None) -> Transition:
    """Resolve once from a settled snapshot. Never reuse a previous hand's board."""
    index = _index(state)
    last = _LAST.get(state.match_format)
    if index is None or last is None:
        return Transition("unknown", "calendar")
    if rules is None or not _valid(rules, last):
        return Transition("unknown", "rules")
    if index > last + rules.extra_rounds:
        return Transition("unknown", "outside_schedule")
    if None in (state.dealer, state.honba, state.sticks, *state.scores):
        return Transition("unknown", "snapshot")
    repeat = _repeat(state, result, rules) if result is not None else None
    if repeat is None:
        return Transition("unknown", "outcome")

    scores = list(state.scores)
    sticks = state.sticks
    if result.kind == "win":
        scores[result.winner] += sticks * 1000
        sticks = 0
    ranking = tuple(sorted(rules.tie_order, key=scores.__getitem__, reverse=True))
    reason = _end_reason(rules, result.kind, index - last, repeat,
                         scores, ranking[0], state.dealer)
    if reason:
        if rules.final_pot == "leader":
            scores[ranking[0]] += sticks * 1000
            sticks = 0
        return Transition("end", reason, tuple(scores), sticks, ranking)

    nxt = index if repeat else index + 1
    dealer = state.dealer if repeat else (state.dealer + 1) % 4
    honba = state.honba + 1 if repeat or result.kind != "win" else 0
    hand = NextHand(_WINDS[nxt // 4], nxt % 4 + 1, dealer, honba)
    action = "repeat" if repeat else ("extend" if nxt > last else "advance")
    return Transition(action, result.kind, tuple(scores), sticks, ranking, hand)
