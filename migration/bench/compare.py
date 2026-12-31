"""Run from dotnet/ after building Bench in Release."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
from time import perf_counter

root = Path.cwd().parent
bench = root / "migration/bench"
sys.path.insert(0, str(root))


def inputs():
    from benchmarks.offline.latency import scenario, window
    cases = json.loads((root / "migration/fixtures/match.json").read_bytes())
    for i, fmt in enumerate(("east_only", "hanchan")):
        rows = next(c["input"]["rows"] for c in cases if c["id"] == "match.repeated_" + fmt)
        _, before, actual = scenario(i)
        yield dict(format=fmt, rows=[json.dumps(r["data"]) + "\n" for r in rows[:4]],
                   before=before.to_dict(), actual=actual.to_dict(), buttons=list(window(actual).buttons))


def worker(command, folder, warm, offset):
    start = perf_counter()
    with subprocess.Popen([*command, folder, str(warm), str(offset)], stdout=subprocess.PIPE) as p:
        marker = p.stdout.readline().strip()
        startup = perf_counter() - start
        try:
            output, _ = p.communicate(timeout=180)
        except subprocess.TimeoutExpired:
            p.kill()
            p.wait()
            raise
        if p.returncode or marker != b"ready":
            raise RuntimeError("worker failed")
    rows = [json.loads(line) for line in output.splitlines()]
    if len(rows) != warm + 1:
        raise ValueError("missing samples")
    rows[0]["times"]["startup"] = startup
    return rows


def differences(a, b, key):
    if isinstance(a, dict) and isinstance(b, dict):
        for k in sorted(a.keys() | b.keys()):
            if k not in a or k not in b:
                yield key + "." + k
            else:
                yield from differences(a[k], b[k], key + "." + k)
    elif isinstance(a, list) and isinstance(b, list) and len(a) == len(b):
        for i, (x, y) in enumerate(zip(a, b)):
            yield from differences(x, y, f"{key}[{i}]")
    elif type(a) is not type(b) or a != b:
        yield key


def summary(rows):
    from math import ceil
    for metric in sorted(set().union(*(r["times"] for r in rows)) | {"MiB"}):
        values = sorted(r["peak"] / 2**20 for r in rows) if metric == "MiB" else sorted(
            1000 * r["times"][metric] for r in rows if metric in r["times"])
        print(f"{metric:12} {len(values):3} " + " ".join(
            f"{values[ceil(len(values)*q)-1]:9.4f}" for q in (.5, .95, 1)))


def main(quick):
    cold, warm = (1, 2) if quick else (6, 4)
    directory = root / "scratch/097/logs"
    directory.mkdir(parents=True, exist_ok=True)
    commands = {"py": [sys.executable, "-B", bench / "baseline.py"],
                "cs": ["dotnet", bench / "bin/Release/net10.0-windows/Bench.dll"]}
    samples = list(inputs())
    records = []
    for batch in range(cold):
        with tempfile.TemporaryDirectory(dir=directory) as tmp:
            (Path(tmp) / "input.json").write_text(json.dumps(samples), encoding="utf8")
            order = list(commands)[::1 if batch % 2 == 0 else -1]
            runs = {k: worker(commands[k], tmp, warm, batch) for k in order}
        for n, (py, cs) in enumerate(zip(runs["py"], runs["cs"], strict=True)):
            fmt = samples[(batch+n) % 2]["format"]
            diffs = [path for key in ("chain", "local")
                     for path in differences(py[key], cs[key], key)]
            for name, row in (("py", py), ("cs", cs)):
                a = row["chain"]
                if (a["id"], a["action"], a["source"], a["request"]["akagi"]["action_id"],
                    a["request"]["state"]["match_format"]) != ("web-1/1/2", "a2", "cloud", "a1", fmt):
                    diffs.append(name + ".delivery")
                if row["times"]["flow"] >= 5:
                    diffs.append(name + ".timeout")
                del row["chain"], row["local"]
            records.append(dict(batch=batch, cold=n == 0, format=fmt, py=py, cs=cs, errors=diffs))
        print("paired", len(records), flush=True)
    demo = [json.loads(line) for line in subprocess.check_output(
        [*commands["cs"], "demo", "0" if quick else "4"], timeout=180).splitlines()]
    report = root / "scratch/097" / ("quick.json" if quick else "results.json")
    report.write_text(json.dumps(dict(records=records, demo=demo), indent=2), encoding="utf8")
    for k in commands:
        for first in (True, False):
            print(k, "first" if first else "warm", "n p50 p95 max")
            summary([r[k] for r in records if r["cold"] == first])
    print("demo first")
    summary(demo[:1])
    if len(demo) > 1:
        print("demo warm")
        summary(demo[1:])
    errors = [(i, r["errors"]) for i, r in enumerate(records) if r["errors"]]
    print("failed", len(errors), "/", len(records), errors)
    return bool(errors)


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument("--quick", action="store_true")
    sys.exit(main(parser.parse_args().quick))
