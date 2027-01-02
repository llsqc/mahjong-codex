"""Opt-in, single-owner Offline observation. No additional jobs or clock reads."""
from dataclasses import replace

from src.decision.offline import Offline
from src.domain import Answer
from src.replay.reviewlog import ReviewLog


class _Client:
    def __init__(self, client):
        self.client = client
        self.pending = {}

    def decide(self, request, legal, *, deadline, cancel):
        out = self.client.decide(request, legal, deadline=deadline, cancel=cancel)
        # Only retain the immutable original until owner-side validation. Never
        # substitute the verifier's answer or let observation change the outcome.
        slot = self.pending.get(cancel)
        if slot is not None and out.status == "ok" and out.decision_id == request.decision_id:
            slot.append(out.answer)
        return out


class ObservedOffline(Offline):
    """Use like Offline. Supply played(id, action) before advancing the stream."""

    def __init__(self, match_id, reference, client, executor, *, enabled=True,
                 log=None, **options):
        self.review = (ReviewLog() if log is None else log) if enabled else None
        self.observation_errors = 0
        self._tap = _Client(client) if enabled else None
        super().__init__(match_id, reference, self._tap or client, executor, **options)

    def _observe(self, fn, *args):
        if self.review is not None:
            try:
                fn(*args)
            except Exception:
                # No logging of provider exceptions, IDs or payloads.
                self.observation_errors += 1

    def start(self, *args, **kwargs):
        previous = self._run
        run = super().start(*args, **kwargs)
        if previous is not run:
            self._observe(self._begin, run.ticket)
        return run

    def _begin(self, t):
        legal = t.legal.require_complete() if t.legal.complete else None
        self.review.begin(t.decision_id, t.state, legal)
        self._tap.pending[t.stop] = []

    def played(self, decision_id, action):
        self._observe(lambda: self.review.played(decision_id, action))

    def _record(self, t, delivered):
        # Offline also calls this on implicit retirement, cancel and close.
        super()._record(t, delivered)
        self._observe(self._finish_review, t, delivered)

    def _finish_review(self, t, delivered):
        slot = self._tap.pending.pop(t.stop, None)
        if slot is None:
            return
        result = t.result
        if not delivered and result.reason:
            result = replace(result, source="none", action=None, reason="",
                             fallback_reason="timeout", agrees=None)
        pending = t.cloud is not None and not t.cloud.done()
        if pending:
            signal = self.review.late_signal(t.decision_id)

            def completed(_):
                if t.late:
                    signal.set()

            t.cloud.add_done_callback(completed)
        elif t.late:
            self.review.late(t.decision_id)
        corrected = None
        if (slot and not t.short and not t.late and "cloud" in t.stages
                and (not pending or "validate" in t.stages)):
            original = self._original(t, slot[0])
            if original is not None:
                self.review.returned(original, t.stages["cloud"][1], before_terminal=True)
                if result.source == "cloud":
                    corrected = original != t.answer
        ref_timeout = result.fallback_reason == "missing_reference" and t.reference_error == "timeout"
        self.review.finish(result, corrected=corrected, reference_timeout=ref_timeout)

    @staticmethod
    def _original(t, answer):
        if type(answer) is not Answer:
            return None
        try:
            t.request.validate_answer(answer)
        except ValueError:
            return None
        return answer
