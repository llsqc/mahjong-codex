"""Restore a fresh GitHub checkout for the RC3 handoff, without invoking any live service."""
from pathlib import Path
import hashlib
import json
import subprocess
import sys

ENTRY = Path(__file__).resolve().parents[1]
ROOT = ENTRY.parent.parent if ENTRY.name == "control" and ENTRY.parent.name == ".worktrees" else ENTRY
TREES = ROOT / ".worktrees"
CONTROL = TREES / "control"
LANES = {
    "control": ("integration/control", "bea1dd965fd876ea990ca582f52dbca12cf61fef"),
    "csharp": ("integration/csharp", "625fb100605bbdfdb12960c73b36fbe65b5137e3"),
    "cs-perf": ("dev/task-097", "fca97b8edd1f48bedfec5d400ea42c02e2c23c89"),
    "hand": ("dev/task-011", "50660f6367970b39d1e928aef71a7399e522596b"),
    "table": ("dev/task-012", "1511414b0315a39e1485cdbcc15f86d5717eb014"),
    "hud": ("dev/task-013", "5cd5dfe1c7d5746942d3e8f31509322b1638a3d3"),
    "joint": ("dev/task-070", "cc3c80e50d2d1da29da9d129435a0ef0c901afb2"),
    "webcheck": ("dev/task-078", "a96dfe0b77bccd0e600026008d5c283b53dc18c4"),
}


def git(folder, *args):
    return subprocess.check_output(["git", *args], cwd=folder, encoding="utf8").strip()


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def check_tree(path, branch, tip):
    common = git(path, "rev-parse", "--path-format=absolute", "--git-common-dir")
    require(Path(common).resolve() == (ROOT / ".git").resolve(), f"Different repo: {path}")
    require(git(path, "branch", "--show-current") == branch, f"Wrong branch: {path}")
    require(git(path, "rev-parse", "HEAD") == tip, f"Review divergence: {branch}")
    require(not git(path, "status", "--porcelain"), f"Uncommitted work: {path}")


def run(path, script, *args):
    subprocess.run([sys.executable, "-B", "scripts/" + script, *args], cwd=path, check=True)


def restore():
    require(sys.version_info[:2] == (3, 13), "Use Python 3.13")
    require(TREES.resolve() == TREES, "Unexpected linked worktree directory")
    require(git(ROOT, "rev-parse", "--is-shallow-repository") == "false", "Need full history")
    check_tree(ROOT, "main", git(ROOT, "rev-parse", "origin/main"))
    for lane in ("control", "csharp"):
        git(ROOT, "merge-base", "--is-ancestor", LANES[lane][1], "HEAD")
    require((ROOT / "dotnet/src/App").is_dir(), "Missing merged desktop project")
    refs = set(git(ROOT, "for-each-ref", "--format=%(refname:short)", "refs/heads").splitlines())
    pending = []
    for lane, (branch, baseline) in LANES.items():
        path = TREES / lane
        remote = "origin/" + branch
        tip = git(ROOT, "rev-parse", "--verify", remote)
        git(ROOT, "merge-base", "--is-ancestor", baseline, tip)
        require(path.resolve() == path, f"Unexpected linked worktree: {path}")
        if path.exists():
            check_tree(path, branch, tip)
        else:
            require(branch not in refs, f"Existing local branch needs review: {branch}")
            pending.append((path, branch, remote))
    for path, branch, remote in pending:
        git(ROOT, "worktree", "add", "--track", "-b", branch, str(path), remote)
        check_tree(path, branch, git(ROOT, "rev-parse", remote))

    for folder in (ROOT, CONTROL, TREES / "csharp"):
        run(folder, "manage.py", "verify")
    run(ROOT, "export_demo_v1.py")
    hashes = json.loads((ROOT / "reports/TASK-121/demo-v1-hashes.json").read_bytes())
    for lane in ("control", "csharp", "cs-perf"):
        dst = TREES / lane / "scratch/demo-v1"
        require(dst.resolve() == dst, f"Unexpected link: {dst}")
        dst.mkdir(parents=True, exist_ok=True)
        for file in dst.iterdir():
            require(file.name in hashes and file.resolve() == file and file.is_file()
                    and hashlib.sha256(file.read_bytes()).hexdigest() == hashes[file.name],
                    f"Preserving unexpected file: {file}")
        for name, digest in hashes.items():
            file = dst / name
            if not file.exists():
                with file.open("xb") as stream:
                    stream.write((ROOT / "scratch/demo-v1" / name).read_bytes())
            require(hashlib.sha256(file.read_bytes()).hexdigest() == digest, name)
        print(lane, len(hashes), "verified")
    for path in (ROOT, *(TREES / lane for lane in LANES)):
        require(not git(path, "status", "--porcelain"), f"Unexpected changes in {path}")
    print(git(ROOT, "worktree", "list"))
    run(CONTROL, "manage.py", "board", "--all")
    require((TREES / "cs-perf/reports/TASK-097/results.json").is_file(), "Missing 097 results")
    card = (TREES / "csharp/tasks/TASK-097.md").read_text(encoding="utf8")
    status, = [line.split()[1] for line in card.splitlines() if line.startswith("状态 ")]
    print(f"Home snapshot restored. TASK-097 (integration/csharp) {status}. No live tests.")


if __name__ == "__main__":
    restore()
