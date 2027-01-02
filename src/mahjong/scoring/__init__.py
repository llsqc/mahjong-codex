"""Single-winner riichi scoring. Event facts and room compatibility are caller inputs."""
from collections import Counter
from dataclasses import dataclass, replace

from src.domain import Action, State
from src.domain.core import check
from .shapes import fixed_group, index, shapes
from .yaku import evaluate


@dataclass(frozen=True)
class Events:
    riichi: bool | None = None  # default reads State.riichi
    double_riichi: bool = False
    ippatsu: bool = False
    last: bool = False
    kan_win: bool = False
    first_draw: bool = False


@dataclass(frozen=True)
class Score:
    yaku: tuple[tuple[str, int], ...]
    han: int
    fu: int
    yakuman: int
    dora: int
    red: int
    ura: int
    basic: int
    deltas: tuple[int, ...]  # includes honba, excludes riichi sticks
    pot: int  # informational only, awarded by match.resolve


def _basic(han, fu, yakuman):
    if yakuman:
        return 8000 * yakuman
    for threshold, value in ((13, 8000), (11, 6000), (8, 4000), (6, 3000), (5, 2000)):
        if han >= threshold:
            return value
    return min(2000, fu << (han + 2))


def _payments(state, action, basic):
    deltas = [0] * 4
    for payer in range(4):
        if payer == state.self:
            continue
        if action.kind == "ron":
            if payer != action.target:
                continue
            factor = 6 if state.self == state.dealer else 4
            extra = 300
        else:
            factor = 2 if state.dealer in (payer, state.self) else 1
            extra = 100
        amount = (basic * factor + 99) // 100 * 100 + extra * state.honba
        deltas[payer] -= amount
        deltas[state.self] += amount
    return tuple(deltas)


def _next(tile):
    return {8: 0, 17: 9, 26: 18, 30: 27, 33: 31}.get(tile, tile + 1)


def _candidates(state, action, events, settle, ura):
    state.validate_action(action)
    check(action.kind in ("ron", "tsumo"), "win_action")
    tsumo = action.kind == "tsumo"
    tile = state.draw if tsumo else getattr(action, "tile", None)
    check(tile is not None and None not in state.hand, "unknown_hand")
    check(state.dealer is not None and state.round_wind is not None, "unknown_wind")
    seat = 27 + (state.self - state.dealer) % 4
    wind = 27 + "ESWN".index(state.round_wind)
    melds = state.melds[state.self]
    fixed = tuple(map(fixed_group, melds))
    closed = all(not g.exposed for g in fixed)
    flags = getattr(state, "riichi", None)
    declared = flags[state.self] if flags else None
    if events.riichi is None:
        events = replace(events, riichi=declared if closed else False)
    check(all(type(v) is bool for v in vars(events).values()), "unknown_events")
    check(declared is None or declared == events.riichi, "riichi_conflict")
    check(not events.riichi or closed, "open_riichi")
    check(events.riichi or not (events.ippatsu or events.double_riichi), "riichi_required")
    check(not events.first_draw or (tsumo and not any(state.melds) and not events.riichi
                                   and not state.discards[state.self]
                                   and (seat != 27 or not any(state.discards))
                                   and not events.last and not events.kan_win), "first_draw")
    check(not events.kan_win or (not events.last and
          (not tsumo or (any(g.kan for g in fixed) and not events.ippatsu))), "kan_win")

    concealed = state.hand if tsumo else (*state.hand, tile)
    physical = list(concealed)
    for meld in melds:
        physical.extend(meld["consumed"])
        if meld["kind"] != "ankan":
            physical.append(meld["tile"])
    tiles = Counter(map(index, physical))
    indicators = state.dora_indicators
    if settle:
        check(None not in (state.honba, state.sticks), "unknown_payment")
        check(indicators and None not in indicators, "unknown_dora")
        check(None not in ura, "unknown_ura")
        check(len(ura) == (len(indicators) if events.riichi else 0), "ura_count")
    known = tiles + Counter(index(t) for t in (*indicators, *ura) if t is not None)
    check(max(known.values()) <= 4, "tile_count")

    win = index(tile)
    for shape in shapes(tuple(map(index, concealed)), fixed, win, tsumo):
        yaku, fu, limits = evaluate(shape, tiles, win, closed, tsumo, seat, wind, events)
        if not yaku:
            continue
        if not settle:
            yield True
            return
        dora = red = hidden = han = 0
        if not limits:
            dora = sum(tiles[_next(index(t))] for t in indicators)
            red = sum(t.startswith("0") for t in physical)
            hidden = sum(tiles[_next(index(t))] for t in ura)
            han = sum(yaku.values()) + dora + red + hidden
        basic = _basic(han, fu, limits)
        yield Score(tuple(yaku.items()), han, fu, limits, dora, red, hidden, basic,
                    _payments(state, action, basic), state.sticks * 1000)


def has_yaku(state: State, action: Action, events: Events = Events()) -> bool | None:
    """True for complete shape with yaku, False for non-win/no yaku, None if uncertain.
    Caller verifies turn, source, special events, furiten and room rules.
    """
    try:
        return next(_candidates(state, action, events, False, ()), False)
    except ValueError:
        return None


def score(state: State, action: Action, events: Events = Events(), *,
          ura_indicators=()) -> Score | None:
    """Best single win, None if incomplete/no yaku. Missing required data raises ValueError."""
    choices = _candidates(state, action, events, True, tuple(ura_indicators))
    return max(choices, default=None, key=lambda s: (
        s.deltas[state.self], s.yakuman, s.han, s.fu))
