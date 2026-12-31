"""Ordered offline controller. One owner thread, one match, caller-owned executor."""
from dataclasses import dataclass
from math import ceil
from time import monotonic
from types import MappingProxyType

from src.decision import Scheduler, Ticket, Verifier
from src.domain import Reference, State, event_prefix
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.mahjong.cache import Analysis, DrawCache
from src.mahjong.defense import defense_facts
from src.mahjong.rank import Scenario, scenarios
from src.mahjong.risk import Risk, assess
from src.mahjong.shanten import from_state
from src.mahjong.ukeire import for_discards
from src.metrics import Metrics
from src.replay import Prefix
from src.rules.match import Rules
from src.state.memory import StrategyMemory, Summary


class _Scheduler(Scheduler):
    def __init__(self, reference, *args, **kwargs):
        super().__init__(*args, **kwargs)
        self.provider = reference

    def release(self, ticket):
        # Scheduler retains the most recent ticket for deduplication. Once the
        # stream advances, its sequence guard alone suffices.
        with self._lock:
            if self._current is ticket:
                self._current = None

    def snapshot(self, ticket):
        with self._lock:
            stages = {k: end - begin for k, (begin, end) in ticket.stages.items()}
            return stages, ticket.request, ticket.late

    def _reference(self, t, prefix):
        limit = t.end if t.short else t.cutoff
        if self.clock() >= limit or t.stop.is_set():
            return None
        ref = self.provider(prefix, t.legal, deadline=limit, cancel=t.stop)
        if (isinstance(ref, Reference) and ref.decision_id == t.decision_id
                and set(ref.ranked) <= t.actions.keys()):
            return ref
        return None


@dataclass(frozen=True)
class Local:
    decision_id: str
    cache_hit: bool
    analysis: Analysis | None
    memory: Summary | None
    placements: tuple[Scenario, ...] | None
    risks: tuple[Risk, ...] | None


@dataclass(frozen=True)
class Run:
    ticket: Ticket
    local: Local


def _optional(fn, *args):
    try:
        return fn(*args)
    except ValueError:
        return None


def _full(version, state, legal, events):
    actions = legal.require_complete()
    return Analysis(version, state, from_state(state), legal,
                    MappingProxyType(for_discards(state, actions)),
                    MappingProxyType(defense_facts(state, actions, events)))


class Offline:
    """Supply visible rows via update, optionally prepare before the next own draw.

    reference(prefix, legal, *, deadline, cancel) returns Reference or None.
    client.decide follows TASK-022. Neither provider has a live default.
    """
    def __init__(self, match_id: str, reference, client, executor, *,
                 verify: Verifier | None = None, clock=monotonic, version=1):
        self._scheduler = _Scheduler(reference, client, executor, verify=verify, clock=clock)
        self.metrics = Metrics(version, "offline")
        self._match = match_id
        self._memory = StrategyMemory(match_id)
        self._cache = DrawCache()
        self._version = 0
        self._parent = self._prefix = self._summary = self._run = None
        self._closed = False
        self._recorded = False

    def _invalidate(self):
        self._cache.cancel(self._version)
        self._parent = None

    def update(self, prefix: Prefix):
        if self._closed:
            raise RuntimeError("closed")
        old = self._prefix
        if prefix == old:
            return self._summary
        events = event_prefix(prefix.events, prefix.opening.self)
        if (not self._match.strip() or prefix.match_id != self._match or not prefix.hand_id.strip()
                or "/" in prefix.hand_id or "/" in self._match
                or type(prefix.source_seq) is not int or prefix.source_seq < 0
                or old and prefix.source_seq <= old.source_seq
                or events and (events[0].match_id, events[0].hand_id)
                != (self._match, prefix.hand_id)):
            raise ValueError("invalid_prefix")
        self._retire()
        if not (old and self._parent and self._parent[0] == old
                and old.hand_id == prefix.hand_id
                and prefix.source_seq == old.source_seq + 1
                and old.opening == prefix.opening and old.markers == prefix.markers
                and events and events[:-1] == old.events and events[-1].kind == "draw"
                and events[-1].actor == prefix.opening.self and not prefix.ended):
            self._invalidate()
        self._prefix = prefix
        try:
            self._summary = self._memory.update(prefix)
        except ValueError:
            # A gap invalidates the memory cursor. Never reuse a previous summary.
            self._memory.close()
            self._summary = None
            self._invalidate()
        return self._summary

    def _active(self, state):
        p = self._prefix
        if (not p or p.ended or p.opening.self != state.self or self._closed
                or p.events and p.events[-1].kind in ("ron", "tsumo")
                or p.markers and p.markers[-1].kind == "ryukyoku"):
            raise ValueError("inactive")
        return p

    def prepare(self, state: State, rules: ActionRules, *, passed=PassedWin.UNKNOWN):
        p = self._active(state)
        self._invalidate()
        self._version += 1
        job = self._cache.start(self._version, state, rules, events=p.events, passed=passed)
        self._parent = (p, rules)
        return job

    def start(self, state: State, window: Window, rules: ActionRules, *, started,
              deadline=None, passed=PassedWin.UNKNOWN, eligible=None,
              match_rules: Rules | None = None, scoring_events=None, style="balanced",
              goal: str | None = None):
        p = self._active(state)
        key = (state, window, rules, passed, eligible, match_rules, scoring_events, style, goal)
        if self._run:
            if self._key != key:
                raise ValueError("conflicting_snapshot")
            self._scheduler.start(p, state, self._run.ticket.legal, started=started,
                                  deadline=deadline)
            return self._run

        if (window.phase == "draw" and p.events and p.events[-1].kind == "draw"
                and (p.events[-1].actor != state.self
                     or p.events[-1].payload["tile"] != state.draw)):
            raise ValueError("draw_mismatch")
        legal = enumerate_actions(state, window, rules, passed=passed, eligible=eligible)
        hit = None
        if (self._parent and self._parent[0] != p and self._parent[1] == rules
                and p.events[-1].payload["tile"] == state.draw and legal.complete):
            entry = self._cache.lookup(self._version, state, window, eligible=eligible)
            # A projection from an empty prefix omits the draw event. With
            # nonempty rivers that would skip defense's history validation.
            if (entry and entry.version == self._version and entry.state == state
                    and entry.result == legal and self._cache.current(entry.version)
                    and (self._parent[0].events or not any(state.discards))):
                hit = entry
        self._invalidate()
        ticket = self._scheduler._start(p, state, legal, started=started, deadline=deadline,
                                        scoring_events=scoring_events, style=style, confirmed=hit,
                                        match_rules=match_rules, goal=goal)
        analysis = hit or _optional(_full, self._version, state, legal, p.events)
        placements = _optional(scenarios, state, match_rules) if match_rules else None
        risks = _optional(assess, state, legal.actions, p.events) if legal.complete else None
        local = Local(p.decision_id, hit is not None, analysis, self._summary, placements, risks)
        self._recorded = False
        self._key = key
        self._run = Run(ticket, local)
        return self._run

    def _record(self, t, delivered):
        d = t.result
        shown = delivered and d.action is not None
        code = d.fallback_reason
        stages, request, late = self._scheduler.snapshot(t)
        elapsed = int((self._scheduler.clock() - t.start) * 1000)
        self.metrics.record(t.decision_id, "steam", t.state.match_format, detected=True,
                            request=request, answer=t.answer, stages=stages,
                            source=d.source if shown else "none",
                            first_ms=elapsed if shown else None,
                            complete_ms=elapsed if shown and d.reason else None,
                            deadline_ms=max(0, ceil((t.end - t.start) * 1000)),
                            legal=shown and d.action in t.legal.require_complete(),
                            reason_valid=shown and bool(d.reason), expired_result=late > 0,
                            fallback_reason=code if shown or code == "missing_reference" else None,
                            error=None if shown else ("unavailable" if code == "missing_reference"
                                                      else code or "timeout"))

    def poll(self, run: Run):
        if not self._run or run is not self._run or self._recorded:
            return None
        t = run.ticket
        decision = self._scheduler.poll(t)
        if t.result is not None:
            self._record(t, decision is not None)
            self._recorded = True
        return decision

    def cancel(self):
        self._invalidate()
        self._stop()

    def _stop(self):
        if self._run:
            self._scheduler.cancel(self._run.ticket)
            self.poll(self._run)

    def _retire(self):
        self._stop()
        if self._run:
            self._scheduler.release(self._run.ticket)
            self._run = self._key = None

    def close(self):
        self._retire()
        self._cache.close()
        self._memory.close()
        self._prefix = self._summary = self._parent = None
        self._closed = True
