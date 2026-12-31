"""Deterministic doubles at the two inference boundaries. No subprocess or network."""
from concurrent.futures import Executor, Future

from src.codex_client.client import Outcome
from src.decision import Scheduler
from src.decision.facts import local_reason
from src.domain import Answer, Reference
from src.mahjong.actions import ActionRules, Window, enumerate_actions
from src.metrics import Metrics


class QueueExecutor(Executor):
    # Keep worker completion outside poll(), even with a single simulated thread.
    def __init__(self):
        self.jobs = []

    def submit(self, fn, /, *args, **kwargs):
        job = Future()
        self.jobs.append((job, fn, args, kwargs))
        return job

    def drain(self):
        while self.jobs:
            job, fn, args, kwargs = self.jobs.pop(0)
            try:
                job.set_result(fn(*args, **kwargs))
            except Exception as exc:
                job.set_exception(exc)


class LocalScheduler(Scheduler):
    # TASK-023 calls akagi.decide directly. Replace only this boundary locally.
    def _reference(self, t, prefix):
        action = next(a for a in t.legal.require_complete()
                      if a.kind == "discard" and a.tsumogiri)
        return Reference(dict(decision_id=prefix.decision_id, action_id=action.id,
                              ranked=[action.id]))


class FakeClient:
    now = 0.0
    interrupt = None
    delay = 0.125

    def decide(self, request, legal, *, deadline, cancel):
        self.now += self.delay
        if self.interrupt:
            self.interrupt()
        # Even after cancellation, deliberately return a well-formed stale answer.
        choice = request.akagi.action_id
        if cancel.is_set() or self.now >= deadline:
            choice = next(a.id for a in legal.require_complete() if a.id != choice)
        answer = Answer(dict(decision_id=request.decision_id, action_id=choice,
                             fact_ids=[], reason="offline"))
        return Outcome(request.decision_id, "ok", "ok", answer)


class Decisions:
    def __init__(self):
        self.client = FakeClient()
        self.executor = QueueExecutor()
        self.scheduler = LocalScheduler(self.client, self.executor, clock=lambda: self.client.now)
        self.metrics = Metrics(1, "mjai")
        self.previous = None

    def draw(self, prefix, state, fault):
        legal = enumerate_actions(state, Window("draw", frozenset()),
                                  ActionRules("synthetic", "strict", "off"))
        actions = legal.require_complete()
        client = self.client
        t = self.scheduler.start(prefix, state, legal, started=client.now, deadline=client.now + 6)
        if self.previous and self.scheduler.poll(self.previous) is not None:
            raise ValueError("stale_delivery")
        self.previous = t
        self.executor.drain()
        if self.scheduler.poll(t) is not None:
            raise ValueError("premature_delivery")
        client.delay = 4.625 if fault == "late" else 0.125
        client.interrupt = (lambda: self.scheduler.cancel(t)) if fault == "cancel" else None
        self.executor.drain()
        result = self.scheduler.poll(t)
        client.interrupt = None
        if result is None or self.scheduler.poll(t) is not None:
            raise ValueError("delivery_count")
        if t.request is None or result.decision_id != prefix.decision_id:
            raise ValueError("request_failed")
        shown = result.action is not None
        elapsed = result.elapsed_ms if shown else None
        reason_valid = shown and result.reason == local_reason(t.request, result.action)
        self.metrics.record(result.decision_id, "steam", state.match_format, detected=True,
                            request=t.request, answer=t.answer, source=result.source,
                            first_ms=elapsed, complete_ms=elapsed, deadline_ms=6000,
                            legal=result.action in actions, reason_valid=reason_valid,
                            expired_result=bool(t.late),
                            error=None if shown else result.fallback_reason,
                            fallback_reason=result.fallback_reason if shown else None,
                            stages={k: b - a for k, (a, b) in t.stages.items()})
        return t.request, result, t.late
