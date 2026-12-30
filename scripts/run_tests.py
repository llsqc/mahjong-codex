"""Run each unittest directory in a fresh interpreter from the checkout root."""
from pathlib import Path
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]


def run_python(root):
    tests = root / "tests"
    suites = [d for d in sorted(tests.iterdir())
              if d.is_dir() and any(d.rglob("test*.py"))]
    if not suites:
        print("ERROR no Python test suites", flush=True)
        return False
    failed = []
    for directory in suites:
        print(f"== {directory.name} ==", flush=True)
        result = subprocess.run(
            [sys.executable, "-m", "unittest", "discover", "-s", str(directory), "-v"],
            cwd=root,
        )
        if result.returncode:
            failed.append(directory.name)
    print(f"Python suites: {len(suites)}, failed: {failed}", flush=True)
    return not failed


def run_rust(root):
    if not (root / "scratch/upstream/native_bot/Cargo.toml").is_file():
        print("SKIP TASK-004 Rust: missing scratch/upstream/native_bot (see TASK-004 report)")
        return True
    if not shutil.which("cargo"):
        print("SKIP TASK-004 Rust: cargo unavailable")
        return True
    return subprocess.run(
        ["cargo", "test", "--offline", "--locked", "--manifest-path", "src/akagi/Cargo.toml"],
        cwd=root,
    ).returncode == 0


if __name__ == "__main__":
    python_ok = run_python(ROOT)
    rust_ok = run_rust(ROOT)
    sys.exit(0 if python_ok and rust_ok else 1)
