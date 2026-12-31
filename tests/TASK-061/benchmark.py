"""Offline comparison with the pinned TASK-058 implementation."""
import platform
import subprocess
import sys
from dataclasses import asdict
from statistics import median
from time import monotonic
from types import ModuleType

from src.mahjong.shanten import _suit
from .test_pool import SearchPool, actions, fixture, reds, search, snapshot, submit, wait


def baseline():
    module = ModuleType("baseline058")
    sys.modules[module.__name__] = module
    source = subprocess.check_output(
        ["git", "show", "212af43:src/mahjong/lookahead/__init__.py"])
    exec(compile(source, "baseline058", "exec"), vars(module))
    return module.search


def main():
    print(platform.system(), platform.machine(), platform.python_version())
    state = snapshot()
    old = baseline()
    for name, fn in (("058", old), ("061", search)):
        _suit.cache_clear()
        times = []
        for i in range(11):
            start = monotonic()
            result = fn(state, actions, max_probes=100000, reds=reds)
            times.append((monotonic() - start) * 1000)
            assert result.complete
        print(name, "cold/warm median/min/max", times[0], median(times[1:]),
              min(times[1:]), max(times[1:]), result.probes, len(result.projections))
        if fn is old:
            reference = asdict(result)
        else:
            assert reference == asdict(result)
        start = monotonic()
        result = fn(state, actions, max_probes=100000, reds=reds, deadline=start + .01)
        print("10ms", (monotonic() - start) * 1000, result.status, result.probes,
              len(result.projections))
    with SearchPool() as pool:
        _suit.cache_clear()
        submit(pool, 0, state, time_ms=10)
        print("cold 10ms", wait(pool, 0).elapsed_ms, pool.poll(0).result.status,
              len(pool.poll(0).result.projections))
        _suit.cache_clear()
        updates = []
        for v in range(1, 12):
            submit(pool, v, state)
            updates.append(wait(pool, v))
        assert all(u.result.complete and u.result.projections == updates[0].result.projections
                   for u in updates)
        assert reference == asdict(updates[0].result)
        print("pool cold/warm median/hits", updates[0].elapsed_ms,
              median(u.elapsed_ms for u in updates[1:]), sum(u.cache_hit for u in updates))
        for v, budget, hand in ((12, 10, "h"), (13, 0, "h"), (14, 10, "new")):
            submit(pool, v, state, time_ms=budget, hand=hand)
            u = wait(pool, v)
            print(budget, u.elapsed_ms, u.result.status, u.cache_hit, len(u.result.projections),
                  "over_ms", max(0, u.elapsed_ms - budget))
    for s, candidates, quota in [
        (snapshot(fixture.HAND.replace("3s", "7z")), actions, None),
        (snapshot(), [fixture.cut(kind="riichi")], reds),
        (snapshot(remaining=4), actions, reds),
    ]:
        opts = dict(max_probes=100000, reds=quota)
        assert asdict(old(s, candidates, **opts)) == asdict(search(s, candidates, **opts))
    print("four full comparisons passed")


if __name__ == "__main__":
    main()
