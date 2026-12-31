"""Single-owner, one-match decision stream. No implicit inference providers."""
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from contextlib import AbstractContextManager
from dataclasses import dataclass
from time import monotonic

from src.decision.observer import ObservedOffline
from src.decision.verify import verify
from src.domain import State
from src.mahjong.actions import ActionRules, PassedWin, Window
from src.mahjong.actions.eligibility import scoring_eligibility
from src.mahjong.scoring import Events
from src.replay import Prefix
from src.rules.match import Rules


@dataclass(frozen=True)
class Snapshot:
    prefix: Prefix
    state: State
    window: Window
    rules: ActionRules
    passed: PassedWin = PassedWin.UNKNOWN
    scoring: Events | None = None
    match_rules: Rules | None = None
    goal: str | None = None
    style: str = "balanced"


@dataclass(frozen=True)
class _Eligible:
    # Offline compares eligibility by equality on repeated submissions.
    events: Events | None

    def __call__(self, state, window, action):
        return scoring_eligibility(self.events)(state, window, action)


def _check(snapshot):
    p, state, w = snapshot.prefix, snapshot.state, snapshot.window
    if (p.ended or p.pending_reach is not None or not p.events
            or any(getattr(p.opening, key) != getattr(state, key)
                   for key in ("self", "match_format", "round_wind", "round_number",
                               "dealer", "honba"))):
        raise ValueError("snapshot_mismatch")
    indicators = (*p.opening.dora_indicators,
                  *(m.tile for m in p.markers if m.kind == "dora"))
    if state.dora_indicators != indicators:
        raise ValueError("dora_mismatch")
    if not any(m.kind == "reach_accepted" for m in p.markers):
        if state.scores != p.opening.scores or state.sticks != p.opening.sticks:
            raise ValueError("score_mismatch")
    if not any(e.kind in ("ankan", "kakan", "daiminkan") for e in p.events):
        remaining = getattr(state, "remaining", None)
        if remaining is not None and remaining != 70 - sum(e.kind == "draw" for e in p.events):
            raise ValueError("remaining_mismatch")
    last = p.events[-1]
    if w.phase == "draw":
        valid = (last.actor == state.self and last.kind == "draw"
                 and last.payload["tile"] == state.draw)
    elif w.phase == "after_call":
        valid = last.actor == state.self and last.kind in ("chi", "pon")
    else:
        kinds = ("discard", "riichi") if w.phase == "discard" else (w.phase,)
        valid = (last.actor == w.target and last.kind in kinds
                 and (w.tile in last.payload["consumed"] if w.phase == "ankan"
                      else w.tile == last.payload.get("tile")))
    if not valid:
        raise ValueError("window_mismatch")

    # Preserve red identities. Called discards remain in their original river.
    hand = Counter(p.opening.hand)
    rivers = [[] for _ in range(4)]
    for e in p.events:
        tile = e.payload.get("tile")
        if e.kind in ("discard", "riichi"):
            rivers[e.actor].append(tile)
        if e.actor == state.self:
            if e.kind == "draw":
                hand[tile] += 1
            elif e.kind in ("discard", "riichi", "kakan"):
                hand[tile] -= 1
            elif e.kind in ("chi", "pon", "ankan", "daiminkan"):
                hand.subtract(e.payload["consumed"])
    if (hand != Counter(state.hand)
            or rivers != [[d if isinstance(d, str) else d["tile"] for d in river]
                          for river in state.discards]):
        raise ValueError("history_mismatch")


class Session(AbstractContextManager):
    """Inject reference and client. External executors and providers remain caller-owned."""

    def __init__(self, match_id, reference, client, *, executor=None, clock=monotonic):
        self.match_id = match_id
        self._owned = ThreadPoolExecutor(2) if executor is None else None
        self._app = ObservedOffline(match_id, reference, client,
                                    self._owned or executor, clock=clock, verify=verify)
        self._cursor = None

    @property
    def cursor(self):
        return self._cursor

    @property
    def review(self):
        return self._app.review

    @property
    def observation_errors(self):
        return self._app.observation_errors

    def update(self, prefix: Prefix):
        """Advance on every public event, including those without decisions."""
        old = self._cursor
        if old and old.hand_id == prefix.hand_id and (
                old.opening != prefix.opening or prefix.events[:len(old.events)] != old.events
                or prefix.markers[:len(old.markers)] != old.markers):
            raise ValueError("conflicting_history")
        self._app.update(prefix)
        self._cursor = prefix

    def submit(self, snapshot: Snapshot, *, started, deadline):
        """Absolute monotonic seconds. Repeats can only tighten the deadline."""
        _check(snapshot)
        self.update(snapshot.prefix)
        return self._app.start(snapshot.state, snapshot.window, snapshot.rules,
                               started=started, deadline=deadline, passed=snapshot.passed,
                               eligible=_Eligible(snapshot.scoring), scoring_events=snapshot.scoring,
                               match_rules=snapshot.match_rules, style=snapshot.style,
                               goal=snapshot.goal)

    def poll(self, run):
        return self._app.poll(run)

    def played(self, decision_id, action):
        self._app.played(decision_id, action)

    def cancel(self):
        self._app.cancel()

    def close(self):
        try:
            self._app.close()
        finally:
            self._cursor = None
            if self._owned is not None:
                self._owned.shutdown(wait=True)

    def __exit__(self, *exc):
        self.close()
