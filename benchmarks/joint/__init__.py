"""Synthetic last hands using the accepted 067/062 stack."""
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
from time import monotonic, sleep

from src.codex_client.client import Outcome
from src.decision.observer import ObservedOffline
from src.decision.pipeline import FORMATS, ROOM, cpu_reference, run_case
from src.decision.verify import verify
from src.domain import Reference
from src.mahjong.actions import PassedWin, Window
from src.mahjong.actions.eligibility import scoring_eligibility
from src.mahjong.scoring import Events
from src.manual import _RULES
from src.manual.turns import example, prepare
from src.replay import Replay
from .limit import Ledger, LimitedClient, WORKER


def synthetic(prefix, legal, **options):
    key = legal.require_complete()[0].id
    return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))


def offline(cpu=False):
    provider = cpu_reference(WORKER) if cpu else synthetic
    for fmt in FORMATS:
        row = run_case(fmt, "normal", provider)
        yield dict(mode="cpu_mock" if cpu else "mock", format=fmt, reserved=0,
                   turn_start=0, unsent="offline", ok=row["ok"], stages_ms=row["stages_ms"])


class Audit:
    outcome = None

    def __init__(self, client, blocked):
        self.client = client
        self.blocked = blocked

    def decide(self, request, legal, **options):
        if self.blocked:
            return Outcome(code="batch_stopped")
        self.outcome = self.client.decide(request, legal, **options)
        return self.outcome


def measure(fmt, reference, audit, *, clock=monotonic, executor_factory=ThreadPoolExecutor):
    doc = example(fmt)
    doc["rows"][0].update(kyoku=4, scores=[29200, 31200, 21000, 18600])
    _, state, legal = prepare(doc)
    match = fmt + "-joint"
    with executor_factory(2) as pool, closing(
            ObservedOffline(match, reference, audit, pool, clock=clock, verify=verify)) as app:
        for prefix in Replay(match, doc["seat"], fmt).play(doc["rows"]):
            app.update(prefix)
        scoring = Events()
        start = clock()
        run = app.start(state, Window("draw", frozenset(doc["buttons"])), _RULES,
                        started=start, deadline=start + 6, passed=PassedWin.CLEAR,
                        eligible=scoring_eligibility(scoring), scoring_events=scoring,
                        match_rules=ROOM, goal="争一")
        t = run.ticket
        if t.legal.require_complete() != legal.require_complete():
            raise ValueError("snapshot")
        while True:
            shown = app.poll(run)
            if t.result is not None:
                elapsed = (clock() - start) * 1000
                break
            sleep(.001)
    # Pool cleanup and pipe shutdown are outside the measured delivery.
    out = audit.outcome
    timings = out.timings_ms if out else {}
    delivered = bool(shown and shown.action in legal.actions and shown.reason and elapsed < 5000)
    source = shown.source if delivered else "none"
    return dict(decision_id=t.decision_id, reference=bool(t.reference),
                reference_error=t.reference_error, code=out.code if out else
                ("batch_stopped" if audit.blocked else t.result.fallback_reason or "exception"),
                stages_ms={k: b-a for k, (a, b) in t.stages.items()},
                client_ms={k: round(v, 2) for k, v in timings.items()},
                first_ms=round(out.first_ms, 2) if out and out.first_ms is not None else None,
                verified=source == "cloud", source=source, fallback=t.result.fallback_reason,
                delivery_ms=round(elapsed, 2) if delivered else None,
                terminal_ms=round(elapsed, 2), cutoff_ms=4500, end_ms=5000)


def batch(ledger, client, reference):
    stopped = False
    for fmt in FORMATS:
        audit = Audit(client, stopped)
        try:
            row = measure(fmt, reference, audit)
        except Exception:
            row = dict(code="exception", source="none")
        sent = fmt in ledger.sent
        reserved = fmt in ledger.reserved
        preflight = "ok" if reserved else ("not_run" if not audit.outcome else row["code"])
        row.update(format=fmt, preflight=preflight, reserved=int(reserved), turn_start=int(sent),
                   unsent=None if sent else row["code"])
        # Only a completed call or a sent inference timeout permits the OTHER
        # format, which must still pass all of 022's checks independently.
        timed_out = (row.get("fallback") == "timeout"
                     and row["code"] in ("timeout", "cancelled"))
        stopped = stopped or not sent or not (row["code"] == "ok" or timed_out)
        yield row


def live():
    ledger = Ledger()
    with ledger.file, LimitedClient(ledger) as client:
        ledger.record(batch=13)
        for row in batch(ledger, client, cpu_reference(WORKER)):
            ledger.record(result=row)
            yield row
