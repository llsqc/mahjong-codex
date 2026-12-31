"""Local Windows preflight. Run with python -B -m scripts.releasecheck."""
import hashlib
from importlib.metadata import version
import json
import os
from pathlib import Path
import platform
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import time

ROOT = Path(__file__).resolve().parents[2]
NAME = "MahjongCodexPreview"
# UTF-8 text with native newlines normalized to LF.
PINS = {
    "043/results.json": "9ba7a611eaf2998a386c16e91d65013329fc923c41c5ba647c7a8d39a53fd94f",
    "054/long.jsonl": "9be1bfeb1ffcdaa97176e29591f832794c824037d92b067face484d421c36580",
    "063/integrated.sha256": "8f1a6c2f3026459b74fb2bca16dde41f8804d8c08846950f275df0fdb8c95f0f",
    "064/integrated.json": "92d6cffbe5d576e0e5c586d7e865f8e064ec008f1466d9ebd9e6c4f5a6f7dd63",
}
EXTRA = ("060:test_strategy.py", "061:test_pool.py", "062:test_observer.py", "063:test_turns.py")
SUITES = ("042:test_offline.py", "046:test_melds.py", "049:test_recovery.py",
          "053:test_quality.py", "055:test_endgame.py", "056:test_special.py",
          "058:test_search.py", "059:test_reviewlog.py", *EXTRA,
          "051:test_preview.py", "057:test_practice.py")


def require(condition):
    if not condition:
        raise ValueError("check failed")


def plain(path):
    require(not getattr(path.lstat(), "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT)
    require(path.resolve() == path)


def evidence(root, report):
    from benchmarks.endurance.audit import audit

    records = {}
    for key, pin in PINS.items():
        path = root / "reports" / ("TASK-" + key)
        plain(path)
        data = path.read_text("utf8")
        require(hashlib.sha256(data.encode()).hexdigest() == pin)
        records[key] = data
    latency = json.loads(records["043/results.json"])
    report["historical_mock"] = {
        "sha256_lf": PINS,
        "043": {k: latency[k] for k in ("samples", "equivalent", "local_budget_ms", "measured", "simulated")},
        "054": audit(root / "reports/TASK-054/long.jsonl"),
    }
    return (json.loads(records["064/integrated.json"]),
            {line[66:]: line[:64].lower() for line in records["063/integrated.sha256"].splitlines()})


def stage(root, work):
    # Only tracked Python sources for the offline components. No inherited dist or spec.
    modules = "akagi codex_client decision domain mahjong manual metrics replay rules settings state"
    paths = ["src/" + n for n in modules.split()] + ["benchmarks/quality"]
    tracked = subprocess.check_output(["git", "ls-files", "-z", "--", *paths], cwd=root)
    files = [p for p in tracked.decode().split("\0") if p.endswith(".py")]
    files += ["tests/TASK-" + item.replace(":", "/") for item in SUITES]
    files += ["packaging/preview/build.py", "packaging/preview/entry.py",
              "benchmarks/offline/latency.py", "benchmarks/regression/__main__.py", "reports/TASK-053/baseline.json",
              "contracts/example.json", "tests/TASK-049/worker.py", "tests/TASK-063/example.json"]
    digest = hashlib.sha256()
    for name in sorted(files):
        src = root / name
        plain(src)
        target = work / name
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, target)
        digest.update(name.encode() + b"\0" + hashlib.sha256(target.read_bytes()).digest())
    return digest.hexdigest()


def inventory(package, allowed):
    plain(package)
    files = {}
    for path in package.rglob("*"):
        plain(path)
        name = path.relative_to(package).as_posix()
        if path.is_dir():
            require(name == "_internal")
            continue
        require(path.is_file() and name in allowed)
        files[name] = hashlib.sha256(path.read_bytes()).hexdigest()
    require(files.keys() == allowed.keys())
    for name, digest in files.items():
        if name.lower().endswith((".dll", ".pyd")):
            require(allowed[name] == digest)
    return dict(sorted(files.items()))


def run(work, *args, timeout=300):
    env = dict(os.environ, PYTHONDONTWRITEBYTECODE="1", PYTHONUTF8="1",
               TEMP=str(work / "scratch"), TMP=str(work / "scratch"))
    env.pop("PYTHONPATH", None)
    return subprocess.run([sys.executable, "-B", *args], cwd=work, env=env,
                          stdin=subprocess.DEVNULL, capture_output=True,
                          timeout=timeout, check=True)


def suite(work, filename, count):
    result = run(work, "-m", "unittest", "tests/TASK-" + filename)
    require(re.search(rb"^Ran " + str(count).encode() + rb" tests in ", result.stderr, re.M)
            and result.stderr.rstrip().endswith(b"\nOK"))
    return count


def demo(package, work):
    # One local process start plus synthetic demo. Not an inference latency.
    env = {"SystemRoot": os.environ["SystemRoot"]}
    env.update(PATH=str(Path(env["SystemRoot"]) / "System32"),
               TEMP=str(work / "scratch"), TMP=str(work / "scratch"))
    start = time.monotonic()
    result = subprocess.run([package / (NAME + ".exe"), "--demo"], cwd=work / "scratch",
                            env=env, stdin=subprocess.DEVNULL, capture_output=True,
                            timeout=20, check=True)
    require("建议打 1z" in result.stdout.decode("utf8"))
    return round((time.monotonic() - start) * 1000, 3)


def check(work, report):
    report["stage"] = "evidence"
    expected, allowed = evidence(ROOT, report)
    report["stage"] = "snapshot"
    report["commit"] = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT).decode().strip()
    report["versions"] = {k: version(k) for k in ("pyinstaller", "pyinstaller-hooks-contrib", "pefile")}
    report["inputs_sha256"] = stage(ROOT, work)
    (work / "scratch").mkdir()
    report["stage"] = "064"
    flags = [arg for item in EXTRA for arg in ("--include", item)]
    try:
        regression = json.loads(run(work, "-m", "benchmarks.regression", *flags).stdout)
    except subprocess.CalledProcessError as exc:
        # Only expose known identifiers even when a child emits unexpected text.
        try:
            suites = json.loads(exc.stdout)["suites"]
            report["failed_suites"] = [key for key, value in expected["suites"].items()
                                       if suites.get(key) != value]
        except (ValueError, TypeError, KeyError, AttributeError):
            pass
        raise
    require(regression == expected and regression["ok"] is True)
    report["064"] = regression
    report["stage"] = "057"
    report["057"] = suite(work, "057/test_practice.py", 8)
    report["stage"] = "build"
    run(work, "packaging/preview/build.py")
    report["stage"] = "inventory"
    package = work / "dist" / NAME
    files = inventory(package, allowed)
    report["stage"] = "051"
    report["051"] = suite(work, "051/test_preview.py", 9)
    report["stage"] = "demo"
    report["demo_process_ms"] = demo(package, work)
    require(inventory(package, allowed) == files)
    report["files_sha256"] = files
    report["stage"] = "complete"


def main():
    report = dict(scope="local_mock_preflight", ok=False, stage="setup",
                  python=platform.python_version(), os=platform.version(), arch=platform.machine(),
                  untested=["clean_machine", "license_review", "login", "network_isolation",
                            "real_inference", "quota", "game", "visual_capture_overlay", "M5"])
    start = time.monotonic()
    try:
        scratch = ROOT / "scratch"
        scratch.mkdir(exist_ok=True)
        plain(scratch)
        work = Path(tempfile.mkdtemp(prefix="releasecheck-", dir=scratch))
        report["run"] = work.name
        check(work, report)
        report["ok"] = True
    except Exception as exc:
        report["error"] = type(exc).__name__
        if isinstance(exc, subprocess.CalledProcessError):
            report["exit_code"] = exc.returncode
    report["seconds"] = round(time.monotonic() - start, 3)
    print(json.dumps(report, indent=2, sort_keys=True))
    return int(not report["ok"])


if __name__ == "__main__":
    sys.exit(main())
