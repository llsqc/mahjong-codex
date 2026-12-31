"""Paired local analysis benchmark and independent virtual-time scheduler probe."""
import argparse
from concurrent.futures import Future
import json
from statistics import median
from time import perf_counter_ns

from src.codex_client.client import Outcome
from src.decision import Scheduler
from src.domain import Answer, Reference, State
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.mahjong.cache import Analysis, DrawCache
from src.mahjong.defense import defense_facts
from src.mahjong.shanten import from_state
from src.mahjong.ukeire import for_discards
from src.metrics import Metrics
from src.replay import Replay

RULES = ActionRules("synthetic", "strict", "off")


def window(state):
    # The two tenpai fixtures have a riichi prompt.
    buttons = {"riichi"} if "0m" in state.hand and state.draw in ("0s", "8s") else set()
    return Window("draw", frozenset(buttons))


DRAWS = "9m 5pr E 2s 7p 1m 5sr C 8s 6p".split()
DELAYS = (125, 1000, 4250, 4500, 5000)
PATHS = ("full", "cold", "hit")


def scenario(i):
    hand = ("1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P" if i % 2 == 0 else
            "2m 3m 6m 8m 1p 1p 4p 6p 7p 2s 4s 9s N").split()
    rows = [dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0, honba=0,
                 kyotaku=0, scores=[25000]*4, dora_marker="2p",
                 tehais=[hand]+[["?"]*13 for _ in range(3)]),
            dict(type="tsumo", actor=0, pai=DRAWS[i % len(DRAWS)])]
    fmt = "hanchan" if i % 2 else "east_only"
    _, prefix = Replay(f"offline{i}", 0, fmt).play(rows)
    data = dict(prefix.opening.to_dict(), history_complete=True, remaining=70,
                riichi=[False]*4, rule_profile="synthetic")
    tile = prefix.events[-1].payload["tile"]
    actual = State(dict(data, hand=data["hand"]+[tile], draw=tile, remaining=69))
    return prefix, State(data), actual


def full(version, state):
    result = enumerate_actions(state, window(state), RULES, passed=PassedWin.CLEAR)
    return Analysis(version, state, from_state(state), result,
                    for_discards(state, result.actions), defense_facts(state, result.actions, ()))


def measure(version, before, actual, clock=perf_counter_ns):
    cache = None

    def cold():
        nonlocal cache
        cache = DrawCache()
        if cache.start(version, before, RULES, passed=PassedWin.CLEAR).result():
            return cache.lookup(version, actual, window(actual))

    operations = dict(full=lambda: full(version, actual), cold=cold,
                      hit=lambda: cache.lookup(version, actual, window(actual)))
    elapsed, results, errors = {}, {}, {}
    try:
        for name, operation in operations.items():
            start = clock()
            try:
                value = operation()
                if value is None:
                    errors[name] = "miss"
                else:
                    value.result.require_complete()
                    results[name] = value
            except Exception as exc:
                errors[name] = type(exc).__name__
            finally:
                elapsed[name] = clock() - start
    finally:
        if cache is not None:
            cache.close()
    for name in ("cold", "hit"):
        if name in results and results[name] != results.get("full"):
            errors[name] = "mismatch" if "full" in results else "no_baseline"
    return results.get("full"), elapsed, errors


class Inline:
    """Run jobs synchronously so only synthetic inference advances the clock."""
    def submit(self, fn, *args):
        future = Future()
        try:
            future.set_result(fn(*args))
        except Exception as exc:
            future.set_exception(exc)
        return future


class SyntheticScheduler(Scheduler):
    def _reference(self, ticket, prefix):
        first = ticket.legal.require_complete()[0].id
        return Reference(dict(decision_id=ticket.decision_id, action_id=first, ranked=[first]))


class Inference:
    def __init__(self, delay):
        self.delay = delay
        self.now = 0

    def decide(self, request, legal, *, deadline, cancel):
        self.now = self.delay / 1000
        answer = Answer(dict(decision_id=request.decision_id, action_id=request.akagi.action_id,
                             fact_ids=[], reason="synthetic"))
        return Outcome(request.decision_id, "ok", "ok", answer)


def simulate(prefix, baseline, delay, ledger):
    client = Inference(delay)
    scheduler = SyntheticScheduler(client, Inline(), clock=lambda: client.now)
    ticket = scheduler.start(prefix, baseline.state, baseline.result, started=0, deadline=6)
    decision = scheduler.poll(ticket)
    expected = "cloud" if delay < 4500 else "fallback" if delay < 5000 else "none"
    shown = decision.source != "none"
    legal = shown and decision.action == baseline.result.require_complete()[0]
    valid = legal and bool(decision.reason)
    start, end = ticket.stages["cloud"]
    ledger.record(prefix.decision_id, "steam", baseline.state.match_format, detected=True,
                  request=ticket.request, answer=ticket.answer, stages={"cloud": end-start},
                  source=decision.source, first_ms=decision.elapsed_ms if shown else None,
                  complete_ms=decision.elapsed_ms if shown else None, deadline_ms=5000,
                  legal=legal, reason_valid=valid,
                  fallback_reason=decision.fallback_reason if shown else None,
                  error=None if shown else decision.fallback_reason)
    return (decision.source == expected and (not shown or valid) and end-start == delay
            and decision.fallback_reason == (None if delay < 4500 else "timeout"))


def summarize(rows, name, budget_ms):
    times = sorted(row["ns"][name] for row in rows)
    return dict(n=len(times), p50_ms=median(times)/1e6,
                p95_ms=times[(95*len(times)-1)//100]/1e6,
                timeout=sum(t >= budget_ms*1_000_000 for t in times),
                failed=sum(name in row["errors"] for row in rows))


def run(samples=20, budget_ms=1000):
    if samples <= 0 or budget_ms <= 0:
        raise ValueError("positive samples and budget required")
    ledger = Metrics(43, "offline")
    rows = []
    for i in range(samples):
        prefix, before, actual = scenario(i)
        baseline, ns, errors = measure(i, before, actual)
        delay = DELAYS[i % len(DELAYS)]
        try:
            if baseline is None:
                errors["simulation"] = "no_baseline"
            elif not simulate(prefix, baseline, delay, ledger):
                errors["simulation"] = "unexpected_decision"
        except Exception as exc:
            errors["simulation"] = type(exc).__name__
        if errors.get("simulation") not in (None, "unexpected_decision"):
            ledger.record(prefix.decision_id, "steam", actual.match_format,
                          detected=False, error="other")
        rows.append(dict(id=prefix.decision_id, ns=ns, errors=errors, simulated_ms=delay))
    audit = ledger.report()
    stats = audit["overall"]
    counts = stats["counts"]
    return dict(samples=samples, equivalent=sum(not any(k in row["errors"] for k in PATHS)
                                                for row in rows),
                local_budget_ms=budget_ms,
                measured={k: summarize(rows, k, budget_ms) for k in PATHS},
                simulated=dict(cutoff_ms=4500, end_ms=5000, n=stats["opportunities"],
                               inference=stats["latency"]["cloud"],
                               inference_timeout=sum(r["ms"].get("cloud", 0) >= 4500
                                                     for r in audit["decisions"]),
                               **{k: counts[k] for k in ("cloud_timeout", "fallback",
                                                        "timeout", "failed", "missed")}),
                rows=rows)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--samples", type=int, default=20)
    parser.add_argument("--budget-ms", type=int, default=1000)
    args = parser.parse_args()
    if min(args.samples, args.budget_ms) <= 0:
        parser.error("positive samples and budget required")
    report = run(args.samples, args.budget_ms)
    print(json.dumps(report, indent=2))
    return int(any(row["errors"] for row in report["rows"]))


if __name__ == "__main__":
    raise SystemExit(main())
