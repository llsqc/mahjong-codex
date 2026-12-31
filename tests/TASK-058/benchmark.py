"""Offline synthetic microbenchmark. Run as a module from the worktree."""
import platform
import statistics
from time import perf_counter

from .test_search import ACTIONS, REDS, search, snapshot


def main():
    state = snapshot()
    print(platform.python_version(), platform.system(), platform.machine())
    times = []
    for _ in range(11):
        start = perf_counter()
        result = search(state, ACTIONS, max_probes=100000, reds=REDS)
        times.append(round(1000 * (perf_counter() - start), 2))
        assert result.complete
    print("cold_ms", times[0], "warm_ms", times[1:], "median", statistics.median(times[1:]))
    print("probes", result.probes)
    for p in result.projections:
        print(p.action_id, "draws", len(p.branches), "terminal",
              sum(b.after_draw == -1 for b in p.branches), "choices",
              sum(len(b.choices) for b in p.branches))
    for controls in ({}, {"max_probes": 1000}, {"max_probes": 100000, "deadline": None}):
        start = perf_counter()
        if "deadline" in controls:
            controls["deadline"] = start + 0.01
        result = search(state, ACTIONS, reds=REDS, **controls)
        print(result.status, result.probes, len(result.projections),
              round(1000 * (perf_counter() - start), 3), "ms")


if __name__ == "__main__":
    main()
