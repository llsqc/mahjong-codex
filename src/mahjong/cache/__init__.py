"""Local one-step projections. Use increasing versions across hand boundaries."""
from concurrent.futures import Future, ThreadPoolExecutor
from contextlib import contextmanager
from dataclasses import dataclass
from threading import Lock
from types import MappingProxyType
from typing import Mapping

from src.domain import Event, Fact, State, event_prefix
from src.mahjong.actions import ActionRules, Eligibility, PassedWin, Result, Window, enumerate_actions
from src.mahjong.defense import defense_facts, visible_counts
from src.mahjong.shanten import Shanten, from_state
from src.mahjong.ukeire import Ukeire, for_discards, unseen_counts


@dataclass(frozen=True, slots=True)
class Analysis:
    version: int
    state: State
    shanten: Shanten
    result: Result
    ukeire: Mapping[str, Ukeire]
    defense: Mapping[str, Fact]


def draws(state: State, reds: tuple[int, int, int] | None = None) -> tuple[str, ...]:
    """Physical alternatives, not probabilities. Optional quotas in m/p/s order."""
    if state.draw is not None or len(state.hand) + 3 * len(state.melds[state.self]) != 13:
        raise ValueError("pre_draw_required")
    if None in state.hand:
        raise ValueError("unknown_hand")
    if reds is not None and (len(reds) != 3 or any(type(n) is not int or n not in range(5)
                                                  for n in reds)):
        raise ValueError("red_quota")
    visible = visible_counts(state)
    options = []
    for tile, left in unseen_counts(state).items():
        if tile not in ("5m", "5p", "5s"):
            if left:
                options.append(tile)
            continue
        red = "0" + tile[1]
        if reds is None:
            if left:
                options.extend((tile, red))
            continue
        quota = reds["mps".index(tile[1])]
        for code, limit in ((tile, 4 - quota), (red, quota)):
            if visible[code] > limit:
                raise ValueError("red_quota_conflict")
            if visible[code] < limit:
                options.append(code)
    return () if getattr(state, "remaining", None) == 0 else tuple(options)


def _project(state, tile, events):
    data = state.to_dict()
    data["hand"].append(tile)
    data["draw"] = tile
    if data.get("remaining") is not None:
        data["remaining"] -= 1
    if events:
        last = events[-1]
        events += (Event(dict(match_id=last.match_id, hand_id=last.hand_id, seq=last.seq + 1,
                              actor=state.self, kind="draw", payload=dict(tile=tile))),)
    return State(data), events


def _compute(version, state, window, rules, passed, eligible, events):
    result = enumerate_actions(state, window, rules, passed=passed, eligible=eligible)
    return Analysis(version, state, from_state(state), result,
                    MappingProxyType(for_discards(state, result.actions)),
                    MappingProxyType(defense_facts(state, result.actions, events)))


# Include every potential riichi so its discard facts are available. This
# hypothetical window never certifies an action and never invokes eligibility.
_SPECULATIVE = Window("draw", frozenset({"riichi", "ankan", "kakan"}))


class DrawCache:
    """One worker and one live version. Close when the owner stops.

    Advance on any change to the pre-draw state, rules, events or win context.
    Use that parent version plus the actual resulting snapshot for lookup.
    A miss requires normal recomputation. Recheck version before downstream use.
    """

    def __init__(self):
        self._pool = ThreadPoolExecutor(max_workers=1, thread_name_prefix="mahjong-draw")
        self._lock = Lock()
        self._version = -1
        self._closed = False
        self._job = None
        self._entries = {}

    @contextmanager
    def _replace(self, version=None, *, closing=False):
        # Future.cancel runs user callbacks inline. Never call it under the lock.
        previous = None
        try:
            with self._lock:
                if closing:
                    self._closed = True
                elif self._closed:
                    raise RuntimeError("closed")
                elif type(version) is not int or version <= self._version:
                    raise ValueError("stale_version")
                else:
                    self._version = version
                previous, self._job = self._job, None
                self._entries.clear()
                yield
        finally:
            if previous is not None:
                previous.cancel()

    def start(self, version: int, state: State, rules: ActionRules, *,
              reds: tuple[int, int, int] | None = None, events=(),
              passed: PassedWin = PassedWin.UNKNOWN, reaction: Window | None = None,
              eligible: Eligibility | None = None) -> Future:
        """Optional current reaction first. eligible must be local and thread-safe."""
        with self._replace(version):
            tiles = draws(state, reds)
            prefix = event_prefix(events, state.self)
            if reaction is not None and reaction.phase not in ("discard", "ankan", "kakan"):
                raise ValueError("reaction_phase")
            self._rules = rules
            self._reaction = reaction
            self._eligible = eligible
            self._job = self._pool.submit(self._run, version, state, rules, tiles,
                                          prefix, passed, reaction, eligible)
            return self._job

    def _run(self, version, state, rules, tiles, events, passed, reaction, eligible):
        flags = getattr(state, "riichi", None)
        after = passed.own_draw(riichi=flags[state.self] if flags else None)
        keys = (None, *tiles) if reaction else tiles
        for key in keys:
            if not self.current(version):
                return False
            if key is None:
                entry = _compute(version, state, reaction, rules, passed, eligible, events)
            else:
                projected, prefix = _project(state, key, events)
                entry = _compute(version, projected, _SPECULATIVE, rules, after, None, prefix)
            with self._lock:
                if version != self._version or self._job is None:
                    return False
                self._entries[key] = entry
        return True

    def current(self, version: int) -> bool:
        with self._lock:
            return type(version) is int and version == self._version and self._job is not None

    def lookup(self, version: int, actual: State, window: Window, *,
               eligible: Eligibility | None = None) -> Analysis | None:
        with self._lock:
            if type(version) is not int or version != self._version:
                return None
            entry = self._entries.get(actual.draw)
            if entry is None or entry.state != actual:
                return None
            if actual.draw is None:
                if window != self._reaction or eligible is not self._eligible:
                    return None
                return entry
            rules = self._rules
        if window.phase != "draw":
            return None
        result = enumerate_actions(actual, window, rules, passed=entry.result.passed,
                                   eligible=eligible)
        # Button filtering may renumber IDs. Only reuse exact action bindings.
        cached = {a.id: a for a in entry.result.actions}
        ids = {a.id for a in result.actions if a.kind in ("discard", "riichi")}
        if any(cached.get(a.id) != a for a in result.actions if a.id in ids):
            return None
        answer = Analysis(version, actual, entry.shanten, result,
                          MappingProxyType({k: v for k, v in entry.ukeire.items() if k in ids}),
                          MappingProxyType({k: v for k, v in entry.defense.items()
                                            if v.action_id in ids}))
        return answer if self.current(version) else None

    def cancel(self, version: int):
        with self._lock:
            if type(version) is int and version == self._version:
                previous, self._job = self._job, None
                self._entries.clear()
            else:
                return
        if previous is not None:
            previous.cancel()

    def close(self):
        with self._replace(closing=True):
            pass
        self._pool.shutdown(wait=True)
