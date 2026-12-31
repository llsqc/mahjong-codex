"""Run in a dedicated Python process so resource deltas are meaningful."""
import argparse
import json
from time import monotonic, process_time, sleep

from .runner import handles, run


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cycles", type=int, default=6, help="per format")
    parser.add_argument("--burst", type=int, default=16, help="games per replay burst")
    parser.add_argument("--pause", type=float, default=.1, help="idle seconds per cycle")
    args = parser.parse_args()
    start, cpu = monotonic(), process_time()
    warm = run("east_only")
    # Record the idle transition seen around 30 s even with no further replay.
    idle = {}
    for second in range(5, 36, 5):
        sleep(5)
        idle[second] = handles()
    results = [run(fmt, **vars(args)) for fmt in ("east_only", "hanchan")]
    print(json.dumps(dict(warmup=warm, idle_handles=idle, runs=results, wall_s=round(monotonic()-start, 3),
                          cpu_s=round(process_time()-cpu, 3)), indent=2))
    if any(r["handles_after"] is None or r["handles_after"] > idle[35]
           for r in results):
        raise SystemExit("handle count unavailable or above warmed baseline")


if __name__ == "__main__":
    main()
