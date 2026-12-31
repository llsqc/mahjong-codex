"""TASK-108 synthetic timing experiment. All offsets are virtual milliseconds."""
from dataclasses import dataclass
from math import ceil

from src.codex_client.warmup import Clock, Script, Simulation, Step, Trace


@dataclass(frozen=True)
class Budget:
    read: int = 100
    reference: int = 200
    compute: int = 200
    service: int = 3800
    display: int = 200
    reserve: int = 500


TARGET = Budget()
WINDOW = 5000
KEY = "synthetic/1/1"


@dataclass(frozen=True)
class Result:
    prep_ms: int
    trace: Trace
    fallback_at: int | None
    shown_at: int | None
    end_ms: int


def run(*, warm=False, read=TARGET.read, reference=TARGET.reference,
        compute=TARGET.compute, display=TARGET.display, auth=3906,
        inference=100, cancel=None, operation=None, mode="east_only"):
    """One independent trial. None reference means no local answer is available."""
    optional = (ms for ms in (reference, cancel, operation) if ms is not None)
    for ms in (read, compute, display, auth, inference, *optional):
        if type(ms) is not int or ms < 0:
            raise ValueError("expected nonnegative integer milliseconds")

    times = dict(initialize=150, isolation=50, auth=auth, quota=300,
                 model=50, thread=30, inference=inference, verify=20)
    sim = Simulation(Script(**{k: [Step(v)] * 2 for k, v in times.items()}), Clock())
    if warm and sim.warmup(deadline=WINDOW).code != "ok":
        raise ValueError("synthetic prewarm did not finish before the window")
    start = sim.clock.now

    # Adapt our earlier service stop to 104's deadline-minus-1500 interface.
    cutoff = max(0, WINDOW - TARGET.reserve - max(TARGET.display, display))
    if operation is not None:
        cutoff = min(cutoff, max(0, operation - 1500))
    stop = min(cutoff, cancel) if cancel is not None else cutoff
    # Reference and computation start together after read. 104 waits only
    # for the remaining reference time, measured from the original start.
    sim.clock.advance(min(read + compute, stop))
    ready = None if reference is None else read + reference
    trace = sim.decide(mode, KEY, started=start,
                       reference=None if ready is None else (KEY, ready),
                       deadline=start + cutoff + 1500,
                       cancel_at=None if cancel is None else start + cancel)
    sim.close()
    end = trace.elapsed_ms
    fallback = None
    if trace.code == "timeout" and ready is not None and ready < cutoff:
        fallback = end
    if trace.code != "ok" and fallback is None:
        return Result(start, trace, None, None, end)
    if cancel is not None and cancel <= end + display:
        sim.clock.advance(cancel - end)
        return Result(start, trace, fallback, None, cancel)
    sim.clock.advance(display)
    shown = sim.clock.now - start
    return Result(start, trace, fallback, shown, shown)


def summary(rows):
    # Nearest rank over all terminal times, including non-display outcomes.
    ends = sorted(r.end_ms for r in rows)
    n = len(ends)
    if not n:
        raise ValueError("empty trial group")
    return (n, ends[ceil(n * .50) - 1], ends[ceil(n * .95) - 1],
            sum(r.trace.code == "timeout" for r in rows) / n,
            sum(r.fallback_at is not None for r in rows),
            sum(r.shown_at is not None for r in rows))


def groups():
    for name, options in [
        ("cold", {}), ("warm", dict(warm=True)),
        ("late", dict(warm=True, inference=600)),
        ("cancel", dict(warm=True, cancel=3900)),
        ("missing", dict(reference=None)),
        ("web-warm", dict(warm=True, operation=5000)),
    ]:
        yield name, [run(auth=ms, **options) for ms in range(3200, 3400, 10)]


if __name__ == "__main__":
    print("case n p50 p95 timeout_rate fallbacks shown")
    for name, rows in groups():
        print(name, *summary(rows))
