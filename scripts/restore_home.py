"""Restore the local checkout from already fetched origin refs, without live services."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import re
if __package__:
    from . import scopes
else:
    import scopes

ENTRY = Path(__file__).resolve().parents[1]
ROOT = ENTRY.parent.parent if ENTRY.name == "control" and ENTRY.parent.name == ".worktrees" else ENTRY
TREES = ROOT / ".worktrees"
CONTROL = TREES / "control"
LANES = {
    "control": "integration/control", "csharp": "integration/csharp",
    "hand": "dev/task-011", "table": "dev/task-012", "hud": "dev/task-013",
    "joint": "dev/task-070", "webcheck": "dev/task-078",
}
OPTIONAL = {"cs-perf": "dev/task-097", "steam-home": "validation/steam-home"}


def git(folder, *args):
    return subprocess.check_output(["git", *args], cwd=folder, encoding="utf8").strip()


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def preflight(path, branch, tip):
    common = git(path, "rev-parse", "--path-format=absolute", "--git-common-dir")
    require(Path(common).resolve() == ROOT / ".git", f"Different repo: {path}")
    require(Path(git(path, "rev-parse", "--show-toplevel")).resolve() == path, f"Wrong root: {path}")
    require(git(path, "branch", "--show-current") == branch, f"Wrong branch: {path}")
    require(not git(path, "status", "--porcelain", "-uall"), f"Uncommitted work: {path}")
    for marker in ("MERGE_HEAD", "CHERRY_PICK_HEAD", "REVERT_HEAD", "rebase-apply", "rebase-merge"):
        require(not (path / git(path, "rev-parse", "--git-path", marker)).exists(), f"Git busy: {path}")
    old = git(path, "rev-parse", "HEAD")
    if old != tip:
        require(git(path, "merge-base", old, tip) == old, f"Local work or divergence: {branch}")
    return old


def script(folder, name, *args):
    subprocess.run([sys.executable, "-B", "scripts/" + name, *args], cwd=folder, check=True)


def check_data(path, hashes):
    require(path.resolve() == path, f"Unexpected link: {path}")
    if path.exists():
        for f in path.iterdir():
            require(f.name in hashes and f.resolve() == f and f.is_file()
                    and hashlib.sha256(f.read_bytes()).hexdigest() == hashes[f.name],
                    f"Preserving unexpected file: {f}")


def recovery_lanes(show, active):
    """Plan enabled routes and already-published task branches. Never infer new orders."""
    control = "origin/integration/control"
    registry = json.loads(show(control, "management/scopes.json"))
    roles = json.loads(show(control, "management/permissions.json"))
    scopes.validate(registry, roles)
    if "accept" in roles["controller"]:
        for name, spec in registry.items():
            if spec.get("enabled", True):
                for path in ("management/scopes.json", "management/permissions.json", "management/workflow.json"):
                    require(show("origin/integration/" + name, path) == show(control, path),
                            "Unsynced governance: " + name + " " + path)
    lanes = LANES.copy()
    for name, spec in registry.items():
        if not spec.get("enabled", True):
            continue
        branch = "integration/" + name
        require(name not in OPTIONAL and lanes.get(name, branch) == branch, "Route collision: " + name)
        lanes[name] = branch
        ref = "origin/" + branch
        for key in active(ref):
            if scopes.owner(registry, key) != name:
                continue  # the route may still have a stale copy of another route's card
            card = show(ref, "tasks/" + key + ".md").splitlines()
            lane = card[6].removeprefix("工作树 ")
            require(card[6] == "工作树 " + lane and re.fullmatch("[a-z][a-z0-9-]*", lane)
                    and lane not in registry and lane not in OPTIONAL, "Invalid lane: " + key)
            dev = "dev/" + key.lower()
            require(lanes.get(lane, dev) == dev and (dev not in lanes.values() or lanes.get(lane) == dev),
                    "Duplicate lane: " + lane)
            lanes[lane] = dev
    return lanes


def published_tasks(ref):
    result = subprocess.run(["git", "grep", "-l", "-E", "^状态 (ASSIGNED|ACTIVE|BLOCKED|REVIEW)$",
                             ref, "--", "tasks/TASK-*.md"], cwd=ROOT, text=True,
                            encoding="utf8", capture_output=True)
    require(result.returncode in (0, 1), "Cannot inspect " + ref)
    return [Path(line.split(":", 1)[1]).stem for line in result.stdout.splitlines()]


def restore():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--with-perf", action="store_true")
    parser.add_argument("--with-visual", action="store_true")
    parser.add_argument("--check-only", action="store_true")
    args = parser.parse_args()
    require(sys.version_info[:2] == (3, 13), "Use Python 3.13")
    require(TREES.resolve() == TREES, "Unexpected linked worktree directory")
    require(git(ROOT, "rev-parse", "--is-shallow-repository") == "false", "Need full history")
    main = git(ROOT, "rev-parse", "--verify", "refs/remotes/origin/main")
    require(git(ROOT, "cat-file", "-t", main + ":reports/TASK-228/README.md") == "blob", "Missing 228")
    hashes = json.loads(git(ROOT, "show", main + ":reports/TASK-121/demo-v1-hashes.json"))
    require(set(hashes) == {f"demo-{i:02}.json" for i in range(1, 21)}, "Invalid demo inventory")
    lanes = recovery_lanes(lambda ref, path: git(ROOT, "show", ref + ":" + path), published_tasks)
    for lane, requested in (("cs-perf", args.with_perf), ("steam-home", args.with_visual)):
        if requested or (TREES / lane).exists():
            lanes[lane] = OPTIONAL[lane]
    plan = [(ROOT, "main", preflight(ROOT, "main", main), main)]
    for lane, branch in lanes.items():
        path = TREES / lane
        require(path.resolve() == path, f"Unexpected linked worktree: {path}")
        tip = git(ROOT, "rev-parse", "--verify", "refs/remotes/origin/" + branch)
        if path.exists():
            old = preflight(path, branch, tip)
        else:
            require(not git(ROOT, "for-each-ref", "--format=%(refname)", "refs/heads/" + branch),
                    f"Local branch without expected worktree: {branch}")
            old = None
        plan.append((path, branch, old, tip))
    managers = [ROOT] + [p for p, b, _, _ in plan if b.startswith("integration/")]
    data = [base / "scratch/demo-v1" for base in managers]
    for dst in data:
        check_data(dst, hashes)
    for path, branch, old, tip in plan:
        print(branch, (old or "create")[:10], "->", tip[:10], flush=True)
    if args.check_only:
        return
    for path, branch, old, tip in plan:
        if old is None:
            git(ROOT, "worktree", "add", "--track", "-b", branch, str(path), "origin/" + branch)
        elif old != tip:
            require(preflight(path, branch, tip) == old, f"Changed during restore: {path}")
            git(path, "merge", "--ff-only", tip)
        require(preflight(path, branch, tip) == tip, f"Unexpected HEAD: {path}")
    for folder in managers:
        script(folder, "manage.py", "verify")
    script(ROOT, "export_demo_v1.py")
    for dst in data:
        dst.mkdir(parents=True, exist_ok=True)
        for name in hashes:
            if not (dst / name).exists():
                with (dst / name).open("xb") as stream:
                    stream.write((data[0] / name).read_bytes())
        check_data(dst, hashes)
        require(len(list(dst.iterdir())) == 20, f"Incomplete demo: {dst}")
    script(CONTROL, "manage.py", "board", "--all")
    if (CONTROL / "management/workflow.json").is_file():
        script(CONTROL, "manage.py", "sessions")
        print("Reconcile local bindings manually. No sessions started.")
    for path, branch, _, tip in plan:
        require(preflight(path, branch, tip) == tip, f"Changed during restore: {path}")
    print(f"Verified {len(plan)} worktrees, 20 demo files per integration tree. No live tests.")


if __name__ == "__main__":
    restore()
