"""One scheduler per ordered input stream. All absolute times are monotonic seconds."""
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from math import isfinite
from threading import Event, RLock
from time import monotonic
from types import MappingProxyType
from typing import Callable

from src import akagi
from src.codex_client.client import DecisionClient
from src.domain import Action, Answer, Reference, Request, State
from src.domain.decision import index_actions
from src.mahjong.actions import Result
from src.mahjong.cache import Analysis
from src.mahjong.scoring import Events
from src.replay import Prefix
from src.rules.match import Rules
from .endgame import contextual_comparison
from .facts import collect, local_reason

# TASK-024 returns a checked/repaired Answer for the same action, or None to reject.
Verifier = Callable[[Request, Answer], Answer | None]


@dataclass(frozen=True)
class Decision:
    decision_id: str
    source: str  # cloud, fallback, none
    action: Action | None
    reason: str
    fallback_reason: str | None
    elapsed_ms: int
    reference: Action | None
    agrees: bool | None
    applied_style: str | None = None


class Ticket:
    """Read terminal once via Scheduler.poll; result remains available for audit."""
    def __init__(self, prefix, state, legal, start, deadline, style):
        self.decision_id = prefix.decision_id
        self.start = start
        self.end = min(start + 5, deadline)
        self.cutoff = min(start + 4.5, deadline - 1.5)
        self.short = deadline < start + 3
        self.state, self.legal, self.style = state, legal, style
        self.stop = Event()
        self.request = self.answer = self.result = None
        self.reference = self.cloud = None
        self.late = 0
        self.stages = {}
        self.strategy = MappingProxyType({})  # Local action notes only.
        self.warm = None
        self.client_code = self.reference_error = None
        self._delivered = False


class Scheduler:
    """Caller owns client and executor. Poll on each tick and at cutoff/end.

    Pass only synchronized snapshots in order. Cancel on state loss, focus loss
    or player action. A new hand retires the previous one permanently.
    """
    def __init__(self, client: DecisionClient, executor: ThreadPoolExecutor, *,
                 clock=monotonic, verify: Verifier | None = None):
        self.client, self.executor = client, executor
        self.clock, self.verify = clock, verify
        self._lock = RLock()
        self._current = None
        self._hands = set()

    def start(self, prefix: Prefix, state: State, legal: Result, *, started: float,
              deadline: float | None = None, style="balanced",
              scoring_events: Events | None = None, match_rules: Rules | None = None,
              goal: str | None = None) -> Ticket:
        return self._start(prefix, state, legal, started=started, deadline=deadline,
                           style=style, scoring_events=scoring_events, confirmed=None,
                           match_rules=match_rules, goal=goal)

    def _start(self, prefix, state, legal, *, started, deadline, style, scoring_events,
               confirmed: Analysis | None, match_rules=None, goal=None) -> Ticket:
        with self._lock:
            if (not isfinite(started) or started > self.clock()
                    or deadline is not None and not isfinite(deadline)):
                raise ValueError("clock")
            hand = (prefix.match_id, prefix.hand_id)
            seq = prefix.source_seq
            if (type(seq) is not int or seq < 0 or
                    any(not s.strip() or "/" in s for s in hand)):
                raise ValueError("decision_id")
            old = self._current
            if old and old.decision_id == prefix.decision_id:
                if deadline is not None:
                    old.end = min(old.end, deadline)
                    old.cutoff = min(old.cutoff, deadline - 1.5)
                    if self.clock() >= old.end:
                        old.stop.set()
                return old
            if hand in self._hands and (hand != self._hand or seq <= self._seq):
                raise ValueError("stale")
            if old:
                self.cancel(old)
            self._hands.add(hand)
            self._hand, self._seq = hand, seq
            t = self._current = Ticket(prefix, state, legal, started,
                                       deadline if deadline is not None else float("inf"), style)
            if self.clock() >= t.end:
                self._finish(t, "timeout")
                return t
            try:
                actions = legal.require_complete()
                if (prefix.ended or prefix.opening.self != state.self or None in state.hand
                        or len(actions) < 2):
                    raise ValueError("snapshot")
                index_actions(state, actions)
                t.actions = {a.id: a for a in actions}
            except ValueError:
                self._finish(t, "invalid")
                return t
            t.ref_job = self.executor.submit(self._stage, t, "akagi", self._reference, t, prefix)
            # Only Offline can confirm the parent event prefix and live version.
            t.facts = self.executor.submit(self._stage, t, "local", self._facts, t,
                                           prefix.events, scoring_events, confirmed, match_rules, goal)
            return t

    def _facts(self, t, events, scoring, confirmed, rules, goal):
        actions = tuple(t.actions.values())
        reuse = (confirmed,) if confirmed is not None else ()
        facts = collect(t.state, actions, events, scoring, *reuse)
        # DrawCache certifies base analysis only. Use this ticket's context.
        if goal is not None and not t.stop.is_set():
            comparison = contextual_comparison(t.state, actions, rules, goal, scoring, events)
            if comparison is not None:
                facts.update(comparison.v1_facts())
                with self._lock:
                    if self._current is t and not t.stop.is_set() and t.result is None:
                        t.strategy = MappingProxyType(comparison.strategy)
        return facts

    def _stage(self, t, name, fn, *args, **kwargs):
        before = self.clock()
        try:
            return fn(*args, **kwargs)
        finally:
            with self._lock:
                t.stages[name] = (int((before-t.start)*1000), int((self.clock()-t.start)*1000))

    def _reference(self, t, prefix):
        left = (t.end if t.short else t.cutoff) - self.clock()
        if left <= 0 or t.stop.is_set():
            raise akagi.AdapterError("cancelled" if t.stop.is_set() else "timeout")
        ref = akagi.decide(prefix, t.decision_id, t.legal,
                           timeout_ms=max(1, int(left*1000)), cancel=t.stop)
        if (isinstance(ref, Reference) and ref.decision_id == t.decision_id
                and set(ref.ranked) <= t.actions.keys()):
            return ref
        return None

    def _infer(self, t, ref):
        facts = t.facts.result()
        if t.stop.is_set():
            return "cancelled", None
        req = Request(dict(schema_version=1, decision_id=t.decision_id, mode="deep",
                           play_style=t.style, state=t.state.to_dict(), facts=facts,
                           actions=[a.to_dict() for a in t.actions.values()], akagi=ref.to_dict()))
        req.validate_complete(t.legal.require_complete())
        with self._lock:
            limit = t.end if t.short else t.cutoff
            if t is not self._current or t.stop.is_set() or self.clock() >= limit:
                return "timeout", None
            t.request = req
        out = self._stage(t, "cloud", self.client.decide, req, t.legal,
                          deadline=limit, cancel=t.stop)
        with self._lock:
            t.warm = out.warm
            t.client_code = out.code
            if out.answer is not None and (t.short or t.stop.is_set() or self.clock() >= t.cutoff):
                t.late += 1
                return "timeout", None
        if out.status != "ok":
            code = out.status if out.status in ("invalid", "timeout", "cancelled",
                                                 "unsupported", "unavailable") else "invalid"
            return code, None
        if out.decision_id != t.decision_id:
            return "invalid", None
        return self._stage(t, "validate", self._validate, req, out.answer)

    def _validate(self, req, answer):
        req.validate_answer(answer)
        if self.verify is not None:
            checked = self.verify(req, answer)
            req.validate_answer(checked)
            if checked.action_id != answer.action_id:
                raise ValueError("changed_action")
        else:
            action = next(a for a in req.actions if a.id == answer.action_id)
            checked = Answer(dict(answer.to_dict(), fact_ids=[], reason=local_reason(req, action)))
        return None, checked

    def cancel(self, t):
        with self._lock:
            t.stop.set()
            if t.result is None:
                self._finish(t, "cancelled")

    def _finish(self, t, code, answer=None):
        now = self.clock()
        if now >= t.end:
            code, answer = "timeout", None
        elif answer and now >= t.cutoff:
            code, answer = "timeout", None
        ref = t.reference
        action, reason, source, agrees = None, "", "none", None
        if answer:
            t.answer = answer
            action, reason, source = t.actions[answer.action_id], answer.reason, "cloud"
            agrees = action.signature() == ref.signature()
        elif now < t.end and code == "missing_reference":
            reason = "本地参考不可用，请自行判断"
        elif now < t.end and ref and code != "cancelled":
            action, reason, source = ref, local_reason(t.request, ref), "fallback"
        t.result = Decision(t.decision_id, source, action, reason, code,
                            int((now-t.start)*1000), ref, agrees)
        if code != "short_time":
            t.stop.set()

    def _advance(self, t):
        now = self.clock()
        if now >= t.end:
            return self._finish(t, "timeout")
        if not t.reference and t.ref_job.done():
            try:
                ref = t.ref_job.result()
            except akagi.AdapterError as exc:
                t.reference_error = exc.code
                ref = None
            except Exception:
                t.reference_error = "unavailable"
                ref = None
            if not ref:
                t.reference_error = t.reference_error or "invalid"
                return self._finish(t, "missing_reference")
            t.reference = t.actions[ref.action_id]
            if t.short or now < t.cutoff:
                t.cloud = self.executor.submit(self._infer, t, ref)
                if t.short:
                    return self._finish(t, "short_time")
        if now >= t.cutoff and not t.short:
            if not t.reference:
                t.reference_error = "timeout"
            return self._finish(t, "timeout" if t.reference else "missing_reference")
        if t.cloud and t.cloud.done():
            try:
                code, answer = t.cloud.result()
            except Exception:
                code, answer = "invalid", None
            self._finish(t, code, answer)

    def poll(self, t: Ticket) -> Decision | None:
        """Only one consumer wins. Old or expired suggestions are never reissued."""
        with self._lock:
            if t is not self._current:
                return None
            if self.clock() >= t.end:
                t.stop.set()
            if t.result is None:
                self._advance(t)
            if t.result is None or t._delivered:
                return None
            t._delivered = True
            if t.result.reason and self.clock() >= t.end:
                return None
            return t.result
