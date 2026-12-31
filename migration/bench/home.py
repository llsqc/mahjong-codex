"""TASK-217 headless home measurement. Run from dotnet after Release build."""
import json
import sys
from compare import bench, root, summary, worker


def run(quick):
    out = root / "scratch/097"
    out.mkdir(parents=True, exist_ok=True)
    rows = []
    command = ["dotnet", bench / "bin/Release/net10.0-windows/Bench.dll"]
    for batch in range(1 if quick else 6):
        pair = worker(command, "home", 1, batch)
        for i, sample in enumerate(pair):
            if (sample["matches"], sample["hands"], sample["frames"]) != (20, 140, 1498):
                raise ValueError("incomplete home sample")
            rows.append(dict(batch=batch, cold=i == 0, **sample))
        print("home", batch + 1, flush=True)
    for first in (True, False):
        summary([r for r in rows if r["cold"] == first])
    (out / ("home-quick.json" if quick else "home.json")).write_text(
        json.dumps(rows, ensure_ascii=False), encoding="utf8")


if __name__ == "__main__":
    run("--quick" in sys.argv)
