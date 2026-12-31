"""Synthetic last-hand decisions. No live Codex client or implicit worker."""
from concurrent.futures import ThreadPoolExecutor
from contextlib import ExitStack
from time import monotonic, sleep

from src import akagi
from src.decision.observer import ObservedOffline
from src.decision.verify import verify
from src.mahjong.actions import PassedWin, Window
from src.mahjong.actions.eligibility import scoring_eligibility
from src.mahjong.scoring import Events
from src.manual import _RULES
from src.manual.snapshot import _local
from src.manual.turns import example, prepare
from src.replay import Replay
from src.replay.simulation.offline import FakeClient, QueueExecutor
from src.rules.match import Rules

FORMATS = ("east_only", "hanchan")
CASES = ("normal", "missing", "timeout", "cancel")
ROOM = Rules(30000, 4, "negative", True, "tenpai", True, True, True,
             True, True, "leader", (1, 2, 3, 0))


def cpu_reference(worker):
    path = _local(str(worker))
    if path.name.lower() not in ("akagi-worker.exe", "akagi-worker") or not path.is_file():
        raise ValueError("worker")

    def reference(prefix, legal, *, deadline, cancel):
        remaining = int((deadline - monotonic()) * 1000)
        if remaining <= 0:
            raise akagi.AdapterError("timeout")
        return akagi.decide(prefix, prefix.decision_id, legal, worker=path,
                            timeout_ms=remaining, cancel=cancel)
    return reference


class MockCodex(FakeClient):
    """Only the fault cases advance a virtual clock."""
    def __init__(self, case):
        self.requests = []
        self.delay = {"timeout": 4.5, "cancel": .125}.get(case, 0)

    def decide(self, request, legal, **options):
        self.requests.append(request)
        return super().decide(request, legal, **options)


def _review_matches(case, row, ticket):
    if case == "missing":
        return row["akagi"] is None and row["displayed"] is None
    if case == "cancel":
        return row["late"] and row["cancelled"] and row["displayed"] is None
    if not row["player_changed"]:
        return False
    if case == "timeout":
        return (row["timeout"] and row["late"] and row["fallback"]
                and row["displayed"] == row["akagi"])
    answer = ticket.answer
    return (row["corrected"] and row["agree"] and answer
            and answer.reason == ticket.request.facts[f"ukeire.{answer.action_id}"].text)


def run_case(fmt, case, reference, *, pool=None, version=1):
    """One isolated synthetic stream. Caller owns the optional SearchPool."""
    if fmt not in FORMATS or case not in CASES:
        raise ValueError("scenario")
    doc = example(fmt)
    doc["rows"][0].update(kyoku=4, scores=[29200, 31200, 21000, 18600])
    _, state, legal = prepare(doc)
    match = f"{fmt}-{case}"
    client = MockCodex(case)
    virtual = case in ("timeout", "cancel")
    clock = (lambda: client.now) if virtual else monotonic
    calls = []
    returned_ids = []
    reference_ms = None

    def provide(prefix, candidates, *, deadline, cancel):
        nonlocal reference_ms
        calls.append(prefix.decision_id)
        if case == "missing":
            raise akagi.AdapterError("unavailable")
        # Even in a virtual fault replay the CPU process has a real time limit.
        limit = wall_start + (deadline - started) if virtual else deadline
        before = monotonic()
        try:
            ref = reference(prefix, candidates, deadline=limit, cancel=cancel)
            if ref is not None:
                returned_ids.append(ref.decision_id)
            return ref
        finally:
            reference_ms = round((monotonic() - before) * 1000, 2)

    with ExitStack() as stack:
        executor = QueueExecutor() if virtual else stack.enter_context(ThreadPoolExecutor(2))
        app = ObservedOffline(match, provide, client, executor, clock=clock, verify=verify)
        stack.callback(app.close)
        if case == "cancel":
            client.interrupt = app.cancel
        for prefix in Replay(match, doc["seat"], fmt).play(doc["rows"]):
            app.update(prefix)
        scoring = Events()
        wall_start = monotonic()
        started = clock()
        run = app.start(state, Window("draw", frozenset(doc["buttons"])), _RULES,
                        started=started, deadline=started + 6, passed=PassedWin.CLEAR,
                        eligible=scoring_eligibility(scoring), scoring_events=scoring,
                        match_rules=ROOM, goal="争一")
        t = run.ticket
        actions = legal.require_complete()
        if actions != t.legal.require_complete() or run.local.decision_id != prefix.decision_id:
            raise ValueError("snapshot")
        search = "off"
        if pool is not None:
            try:
                pool.submit(version, match, prefix.hand_id, state, actions,
                            time_ms=50, max_probes=2000)
                search = "submitted"
            except (ValueError, RuntimeError):
                search = "unavailable"
        shown = None
        while t.result is None:
            if virtual:
                executor.drain()
            shown = app.poll(run)
            if not virtual and t.result is None:
                sleep(.001)
        wall_ms = round((monotonic() - wall_start) * 1000, 2)
        if search == "submitted":
            update = pool.poll(version)
            search = update.result.status if update else "obsolete"
            pool.cancel(version)
        if shown and shown.action:
            player = next(a for a in actions if a.signature() != shown.action.signature())
            app.played(t.decision_id, player)
        if app.poll(run) is not None or app.observation_errors:
            raise RuntimeError("observation")
    row, = app.review.report()["turns"]
    request = t.request
    if request:
        request.validate_complete(actions)
    endgame = [k for k in request.facts if k.startswith("endgame.")] if request else []
    local_ok = (run.local.analysis is not None and run.local.memory is not None
                and bool(run.local.placements and run.local.risks))
    same = (calls == [prefix.decision_id] and t.result.decision_id == prefix.decision_id
            and all(key == prefix.decision_id for key in returned_ids)
            and all(r.decision_id == r.akagi.decision_id == prefix.decision_id
                    and r.state == state for r in client.requests))
    expected = {"normal": None, "missing": "missing_reference",
                "timeout": "timeout", "cancel": "cancelled"}[case]
    ok = (local_ok and same and len(client.requests) == int(case != "missing")
          and t.result.fallback_reason == expected
          and (case == "missing" or bool(endgame and t.strategy and t.reference))
          and _review_matches(case, row, t))
    # ReviewLog's internal "cloud" marker refers to the simulated client here.
    if row["source"] == "cloud":
        row["source"] = "simulated_codex"
    stages = {("simulated_codex" if k == "cloud" else k): b - a
              for k, (a, b) in t.stages.items()}
    return dict(decision_id=t.decision_id, codex="simulated", same_turn=same,
                requests=len(client.requests), legal=len(actions), endgame=len(endgame),
                reason=shown.reason if shown else "", reference_error=t.reference_error,
                review=row, search=search, wall_ms=wall_ms, reference_wall_ms=reference_ms,
                local_ok=local_ok, virtual_ms=t.result.elapsed_ms if virtual else None,
                clock="virtual" if virtual else "monotonic",
                cutoff_ms=round((t.cutoff - started)*1000), end_ms=round((t.end - started)*1000),
                stages_ms=stages, ok=bool(ok))
