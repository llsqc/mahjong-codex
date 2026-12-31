"""Bounded synthetic lifecycle benchmark. Only inference and decision time are fake."""
import gc
import sys
import threading
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from time import perf_counter

from src.decision.offline import Offline
from src.domain import Reference
from src.mahjong.actions import ActionRules, PassedWin, Window
from src.replay import Replay
from src.replay.simulation import scenario, snapshot
from src.replay.simulation.offline import FakeClient
from src.replay.simulation.scenarios import LENGTH

RULES = ActionRules("synthetic", "strict", "off")
DRAW = Window("draw", frozenset())
FORMATS = ("east_only", "hanchan")


def reference(prefix, legal, **kwargs):
    key = next(a.id for a in legal.require_complete() if a.kind == "discard" and a.tsumogiri)
    return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))


class Gate(FakeClient):
    """Hold a valid reply until the owner has retired its decision."""
    def __init__(self):
        self.entered = threading.Event()
        self.release = threading.Event()

    def decide(self, *args, **kwargs):
        self.entered.set()
        if not self.release.wait(10):
            raise TimeoutError()
        return super().decide(*args, **kwargs)


def begin(app, client, prefix):
    client.entered.clear()
    client.release.clear()
    run = app.start(snapshot(prefix), DRAW, RULES, started=client.now, passed=PassedWin.CLEAR)
    run.ticket.ref_job.result(10)
    run.ticket.facts.result(10)
    if app.poll(run) is not None or not client.entered.wait(10):
        raise RuntimeError("inference_not_pending")
    return run


def finish(app, client, run, mode, counts):
    client.release.set()
    ticket = run.ticket
    ticket.cloud.result(10)
    result = app.poll(run)
    duplicate = app.poll(run)
    stale = int(duplicate is not None)
    if mode == "normal":
        stale += int(result is not None and result.decision_id != ticket.decision_id)
        ok = (result and result.source == "cloud" and result.action == ticket.reference
              and result.reason and not ticket.late)
    else:
        stale += int(result is not None or ticket.result.action is not None)
        ok = ticket.stop.is_set() and ticket.result.fallback_reason == "cancelled" and ticket.late == 1
    counts["stale_outputs"] += stale
    counts["late_replies"] += ticket.late
    if ok and not stale:
        counts[mode] += 1


def play(match_id, fmt, counts):
    client = Gate()
    replay = Replay(match_id, 0, fmt)
    pending = None
    with ThreadPoolExecutor(3, thread_name_prefix="soak") as pool:
        app = Offline(match_id, reference, client, pool, clock=lambda: client.now)
        try:
            for row in scenario(fmt):
                prefix = replay.append(row)
                kind = row["type"]
                if kind in ("start_game", "end_game"):
                    continue
                app.update(prefix)
                if kind == "start_kyoku":
                    if pending:
                        finish(app, client, pending, "switch", counts)
                        pending = None
                    turn = 0
                    if prefix.hand_id == "1":
                        if not app.prepare(snapshot(prefix), RULES).result(30):
                            raise RuntimeError("prepare")
                        counts["populated_entries"] += len(app._cache._entries)
                elif kind == "tsumo" and row["actor"] == 0:
                    turn += 1
                    run = begin(app, client, prefix)
                    counts["cache_hits"] += int(run.local.cache_hit)
                    counts["threads_peak_sample"] = max(counts["threads_peak_sample"],
                                                        threading.active_count())
                    if turn == 3:
                        pending = run
                    else:
                        if turn == 2:
                            app.cancel()
                        finish(app, client, run, "cancel" if turn == 2 else "normal", counts)
            app.close()
            finish(app, client, pending, "close", counts)
            rows = app.metrics.report()["decisions"]
            counts["records"] += len(rows)
            counts["metric_success"] += sum(r["success"] for r in rows)
            counts["metric_cancelled"] += sum(r["error_code"] == "cancelled" for r in rows)
            counts["expired_display"] += sum(r["expired_display"] for r in rows)
        finally:
            client.release.set()
            app.close()
            # No public size API. Read only after worker shutdown.
            counts["retained_entries"] += len(app._cache._entries)
            counts["retained_jobs"] += int(app._cache._job is not None)
            counts["closed"] += 1


def memory_bytes():
    if sys.platform == "win32":
        import ctypes as c

        class Counters(c.Structure):
            _fields_ = [("size", c.c_uint32), ("faults", c.c_uint32),
                        ("sizes", c.c_size_t * 9)]

        info = Counters()
        info.size = c.sizeof(info)
        if not c.windll.psapi.GetProcessMemoryInfo(c.c_void_p(-1), c.byref(info), info.size):
            raise OSError("process_memory")
        return info.sizes[8]  # PROCESS_MEMORY_COUNTERS_EX.PrivateUsage
    import tracemalloc
    return tracemalloc.get_traced_memory()[0]


def phase(pairs, offset):
    start = perf_counter()
    baseline = set(threading.enumerate())
    counts = {fmt: Counter() for fmt in FORMATS}
    samples = []
    errors = Counter()
    for i in range(pairs):
        for fmt in FORMATS:
            c = counts[fmt]
            c["matches"] += 1
            c["planned"] += 3 * (LENGTH[fmt] + 1)
            try:
                play(f"soak-{offset+i}-{fmt}", fmt, c)
            except Exception as exc:
                errors[type(exc).__name__] += 1
            c["remaining_threads"] += len(set(threading.enumerate()) - baseline)
        gc.collect()
        samples.append(memory_bytes())
    for fmt, c in counts.items():
        hands = pairs * (LENGTH[fmt] + 1)
        c["failed"] = c["planned"] - sum(c[k] for k in ("normal", "cancel", "switch", "close"))
        expected = dict(normal=hands, cancel=hands, switch=hands-pairs, close=pairs,
                        records=3*hands, metric_success=hands, metric_cancelled=2*hands,
                        late_replies=2*hands, cache_hits=pairs, closed=pairs,
                        remaining_threads=0, retained_entries=0, retained_jobs=0,
                        stale_outputs=0, expired_display=0)
        if any(c[k] != v for k, v in expected.items()) or c["populated_entries"] < pairs:
            errors["invariant"] += 1
    return dict(seconds=round(perf_counter()-start, 4), pairs=pairs, formats=counts,
                threads_before=len(baseline), threads_after=threading.active_count(),
                memory_bytes=samples, delta_bytes=samples[-1]-samples[0] if pairs > 1 else None,
                errors=errors)


def run(warmup=1, steady=5):
    if any(type(n) is not int or not 1 <= n <= bound
           for n, bound in ((warmup, 20), (steady, 1000))) or steady < 2:
        raise ValueError("warmup 1..20, steady 2..1000 pairs")
    start = perf_counter()
    if sys.platform != "win32":
        import tracemalloc
        owned = not tracemalloc.is_tracing()
        if owned:
            tracemalloc.start()
    try:
        warm = phase(warmup, 0)
        stable = phase(steady, warmup)
        return dict(seconds=round(perf_counter()-start, 4), warmup=warm, steady=stable,
                    memory="private_commit" if sys.platform == "win32" else "traced_python",
                    passed=not (warm["errors"] or stable["errors"]))
    finally:
        if sys.platform != "win32" and owned:
            tracemalloc.stop()
