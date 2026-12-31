"""Single-process offline endurance run. Each journal record is independently readable."""
import json
import os
import sys
import threading
import time
from collections import Counter
from contextlib import contextmanager
from pathlib import Path

from benchmarks import soak

MAX_PAIRS = 10000
LONG_SECONDS = 1800


@contextmanager
def memory_probe():
    # Match soak.memory_bytes without stopping a caller's tracing session.
    import tracemalloc
    owned = sys.platform != "win32" and not tracemalloc.is_tracing()
    if owned:
        tracemalloc.start()
    try:
        yield "private_commit" if sys.platform == "win32" else "traced_python"
    finally:
        if owned:
            tracemalloc.stop()


def run(path: Path, seconds=0):
    """Zero selects one measured pair. Otherwise stop at the first pair past target."""
    if type(seconds) is not int or not 0 <= seconds <= 7200:
        raise ValueError("seconds must be an integer in 0..7200")
    with path.open("x", encoding="utf-8") as journal, memory_probe() as memory:
        def emit(event, **data):
            journal.write(json.dumps(dict(event=event, **data), separators=(",", ":")) + "\n")
            journal.flush()

        baseline = set(threading.enumerate())
        totals = {fmt: Counter() for fmt in soak.FORMATS}
        samples = []
        start = None
        index = 0
        emit("start", pid=os.getpid(), target_s=seconds, memory=memory,
             clock="monotonic_ns", threads=len(baseline), cap=MAX_PAIRS)
        try:
            for index in range(MAX_PAIRS + 1):
                before = time.monotonic_ns()
                if index == 1:
                    start = before
                result = soak.phase(1, index)
                end = time.monotonic_ns()
                extra = len(set(threading.enumerate()) - baseline)
                errors = result["errors"]
                if extra:
                    errors["extra_threads"] += extra
                value = result["memory_bytes"][0]
                elapsed = 0 if start is None else end - start
                for fmt, counts in result["formats"].items():
                    if counts["failed"]:
                        errors["failed_" + fmt] += counts["failed"]
                    if index:
                        total = totals[fmt]
                        for key, count in counts.items():
                            if key == "threads_peak_sample":
                                total[key] = max(total[key], count)
                            else:
                                total[key] += count
                emit("pair" if index else "warmup", index=index, begin_ns=before,
                     end_ns=end, elapsed_ns=elapsed, bytes=value, extra_threads=extra,
                     formats=result["formats"], errors=errors)
                if index:
                    samples.append(value)
                if errors or (index and elapsed >= seconds * 10**9):
                    break
            reached = bool(index and elapsed >= seconds * 10**9)
            summary = dict(passed=reached and not errors, reached=reached,
                           long_passed=reached and not errors and seconds >= LONG_SECONDS,
                           pairs=index, elapsed_ns=elapsed, formats=totals, errors=errors,
                           trend_bytes=dict(first=samples[0], last=samples[-1],
                                            low=min(samples), high=max(samples),
                                            delta=samples[-1]-samples[0]) if samples else None)
            emit("end", **summary)
            return summary
        except BaseException as exc:
            emit("interrupted", index=index, error=type(exc).__name__,
                 elapsed_ns=0 if start is None else time.monotonic_ns()-start)
            raise
