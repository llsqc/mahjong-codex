"""Local Steam decision windows. Only Result.require_complete() certifies actions."""
from collections import Counter
from collections.abc import Callable
from dataclasses import dataclass
from enum import Enum
from itertools import combinations

from src.domain import Action, State, Tile
from src.mahjong.shanten import calculate


@dataclass(frozen=True)
class ActionRules:
    """Confirmed room settings. riichi_kan supports 'off' or unchanged 'waits'."""
    profile: str
    kuikae: str  # strict, same, off
    riichi_kan: str
    riichi_min_remaining: int = 4
    riichi_min_score: int = 1000


@dataclass(frozen=True)
class Window:
    """One synchronized decision. For after_call the last own group is the call."""
    phase: str  # draw, after_call, discard, kakan, ankan (last three are reactions)
    buttons: frozenset[str] | None  # v1 kinds, excluding ordinary tile selection
    target: int | None = None
    tile: str | None = None


# Check yaku and situational eligibility (including robbing a kan), before furiten.
Eligibility = Callable[[State, Window, Action], bool | None]


class PassedWin(Enum):
    UNKNOWN = "unknown"
    CLEAR = "clear"
    TEMPORARY = "temporary"
    RIICHI = "riichi"

    def decline(self, *, missed: bool | None, riichi: bool | None):
        """Feed a verified missed wait, including when choosing a call instead."""
        if self is PassedWin.RIICHI or missed is False:
            return self
        if missed is not True or type(riichi) is not bool:
            return PassedWin.UNKNOWN
        if riichi:
            return PassedWin.RIICHI
        return PassedWin.TEMPORARY

    def own_draw(self, *, riichi: bool | None):
        if self is PassedWin.RIICHI:
            return self
        if self is PassedWin.UNKNOWN and riichi is not False:
            return self
        return PassedWin.CLEAR


@dataclass(frozen=True)
class Result:
    actions: tuple[Action, ...]
    reasons: tuple[str, ...]
    waits: frozenset[str] | None = None
    river_furiten: bool | None = None
    passed: PassedWin = PassedWin.UNKNOWN

    @property
    def complete(self):
        return bool(self.actions) and not self.reasons

    def require_complete(self):
        if not self.complete:
            raise ValueError(self.reasons or ("no_decision",))
        return self.actions


def _base(tile):
    return Tile(tile).base


def _waits(hand, groups):
    if calculate(hand, groups).minimum != 0:
        return frozenset()
    owned = Counter(map(_base, hand))
    for g in groups:
        owned.update(map(_base, g["consumed"]))
        if "tile" in g:
            owned[_base(g["tile"])] += 1
    codes = (f"{n}{suit}" for suit in "mpsz" for n in range(1, 8 if suit == "z" else 10))
    return frozenset(t for t in codes if owned[t] < 4
                     and calculate((*hand, t), groups).minimum == -1)


def _river_tile(entry):
    return entry if isinstance(entry, str) else entry["tile"]


def _remaining(hand, removed):
    return tuple((Counter(hand) - Counter(removed)).elements())


def _forbidden(group, rule):
    if rule == "off":
        return set()
    tile = _base(group["tile"])
    banned = {tile}
    if rule == "strict" and group["kind"] == "chi":
        low, high = sorted(int(_base(t)[0]) for t in group["consumed"])
        if high == low + 1:
            other = high + 1 if int(tile[0]) < low else low - 1
            banned.add(f"{other}{tile[1]}")
    return banned


def _calls(hand, window, me, kan, rule):
    tile = _base(window.tile)
    for size in (2, 3) if kan else (2,):
        for used in sorted(set(combinations(sorted(hand), size))):
            codes = sorted(map(_base, used))
            if codes == [tile] * size:
                kind = "pon" if size == 2 else "daiminkan"
            elif size == 2 and window.target == (me - 1) % 4 and tile[1] != "z":
                seq = sorted([tile, *codes])
                if seq != [f"{int(seq[0][0]) + i}{tile[1]}" for i in range(3)]:
                    continue
                kind = "chi"
            else:
                continue
            move = dict(kind=kind, tile=window.tile, target=window.target, consumed=list(used))
            if size == 3 or set(map(_base, _remaining(hand, used))) - _forbidden(move, rule):
                yield move


def _kans(state, groups, locked, rule):
    hand = state.hand
    for base in sorted(set(map(_base, hand))):
        used = sorted(t for t in hand if _base(t) == base)
        if len(used) == 4:
            move = dict(kind="ankan", consumed=used)
            if locked:
                if rule == "off" or base != _base(state.draw):
                    continue
                before = _waits(_remaining(hand, [state.draw]), groups)
                if not before or before != _waits(_remaining(hand, used), (*groups, move)):
                    continue
            yield move
        elif not locked:
            for g in groups:
                if g["kind"] == "pon" and _base(g["tile"]) == base:
                    yield dict(kind="kakan", tile=used[0],
                               consumed=sorted((*g["consumed"], g["tile"])))


def _discards(state, groups, locked, rules, remaining, reasons):
    banned = _forbidden(groups[-1], rules.kuikae) if state.draw is None else set()
    score = state.scores[state.self]
    closed = all(g["kind"] == "ankan" for g in groups)
    for tile in sorted(set(state.hand)):
        if _base(tile) in banned:
            continue
        choices = []
        if tile == state.draw:
            choices.append(True)
        if not locked and state.hand.count(tile) > int(tile == state.draw):
            choices.append(False)
        for drawn in choices:
            params = dict(tile=tile, tsumogiri=drawn)
            yield dict(kind="discard", **params)
            if (closed and not locked and remaining is not None
                    and remaining >= rules.riichi_min_remaining
                    and calculate(_remaining(state.hand, [tile]), groups).minimum == 0):
                if score is None:
                    reasons.add("score")
                elif score >= rules.riichi_min_score:
                    yield dict(kind="riichi", **params)


def _valid_window(state, window, groups):
    full = len(state.hand) + 3 * len(groups) == 14
    if window.phase in ("draw", "after_call"):
        if not full or window.target is not None or window.tile is not None:
            return False
        if window.phase == "draw":
            return state.draw is not None
        return state.draw is None and bool(groups) and groups[-1]["kind"] in ("chi", "pon")
    target = window.target
    if (full or type(target) is not int or target not in range(4)
            or target == state.self or window.tile is None):
        return False
    if window.phase == "discard":
        river = state.discards[target]
        if not river or _river_tile(river[-1]) != window.tile:
            return False
        return isinstance(river[-1], str) or river[-1].get("called_by") is None
    # Robbing: snapshot includes the just announced group, before replacement draw.
    melds = state.melds[target]
    if window.phase not in ("ankan", "kakan") or not melds:
        return False
    g = melds[-1]
    return g["kind"] == window.phase and (
        window.tile in g["consumed"] if window.phase == "ankan" else window.tile == g["tile"])


def enumerate_actions(state: State, window: Window, rules: ActionRules | None,
                      *, passed: PassedWin = PassedWin.UNKNOWN,
                      eligible: Eligibility | None = None) -> Result:
    """Intersect independent rule enumeration with confirmed Steam button kinds."""
    me = state.self
    groups = state.melds[me]
    if (rules is None or not rules.profile or rules.profile != getattr(state, "rule_profile", None)
            or rules.kuikae not in ("strict", "same", "off")
            or rules.riichi_kan not in ("off", "waits")
            or type(rules.riichi_min_remaining) is not int
            or not 0 <= rules.riichi_min_remaining <= 70
            or type(rules.riichi_min_score) is not int or rules.riichi_min_score < 0):
        return Result((), ("rules",))
    if None in state.hand or not _valid_window(state, window, groups):
        return Result((), ("hand_or_window",))
    flags = getattr(state, "riichi", None)
    if not flags or flags[me] is None:
        return Result((), ("riichi",))
    locked = flags[me]
    if locked and any(g["kind"] != "ankan" for g in groups):
        return Result((), ("open_riichi",))

    reasons = set()
    if not getattr(state, "history_complete", False):
        reasons.add("history")
    remaining = getattr(state, "remaining", None)
    if remaining is None:
        reasons.add("remaining")
    kans = sum(g["kind"] in ("ankan", "daiminkan", "kakan")
               for row in state.melds for g in row)
    if kans > 4:
        return Result((), ("kan_limit",))
    can_kan = bool(remaining) and kans < 4
    reaction = window.phase not in ("draw", "after_call")
    moves = []
    waits = river = win = None
    if reaction:
        waits = _waits(state.hand, groups)
        river = any(_base(_river_tile(d)) in waits for d in state.discards[me])
        if not river and "history" in reasons:
            river = None
        if passed not in (PassedWin.CLEAR, PassedWin.TEMPORARY, PassedWin.RIICHI):
            reasons.add("passed_unknown")
        if ((passed is PassedWin.RIICHI and not locked)
                or (passed is PassedWin.TEMPORARY and locked)):
            reasons.add("passed_conflict")
        if _base(window.tile) in waits and river is False and passed is PassedWin.CLEAR:
            if (window.phase != "ankan"
                    or calculate((*state.hand, window.tile), groups).kokushi == -1):
                win = dict(kind="ron", target=window.target, tile=window.tile)
        if window.phase == "discard" and remaining and not locked:
            moves.extend(_calls(state.hand, window, me, can_kan, rules.kuikae))
    else:
        moves.extend(_discards(state, groups, locked, rules, remaining, reasons))
        if window.phase == "draw":
            if can_kan:
                moves.extend(_kans(state, groups, locked, rules.riichi_kan))
            if calculate(state.hand, groups).minimum == -1:
                win = dict(kind="tsumo", target=me, tile=state.draw)

    if win:
        candidate = Action(dict(id=win["kind"], **win))
        ok = eligible(state, window, candidate) if eligible is not None else None
        if ok is True:
            moves.append(win)
        elif ok is not False:
            reasons.add("win_unknown")

    expected = {m["kind"] for m in moves} - {"discard"}
    buttons = window.buttons or frozenset()
    uncertain_ron = reaction and "win_unknown" in reasons and "ron" in buttons
    if (expected or uncertain_ron) and (reaction or "pass" in buttons):
        expected.add("pass")
        moves.append(dict(kind="pass"))
    if window.buttons is None or expected != buttons:
        reasons.add("buttons")
    actions = []
    for move in moves:
        if move["kind"] == "discard" or move["kind"] in buttons:
            action = Action(dict(id=f"a{len(actions)}", **move))
            state.validate_action(action)
            actions.append(action)
    if not actions:
        reasons.add("no_decision")
    return Result(tuple(actions), tuple(sorted(reasons)), waits, river, passed)
