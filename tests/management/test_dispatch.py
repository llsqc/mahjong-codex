"""Exercise only a temporary repository, synthetic ledgers and local aliases."""
import json
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


class Dispatch(unittest.TestCase):
    def test_offline_round_trip(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp).resolve()
            control = root / ".worktrees/control"
            route = root / ".worktrees/csharp"
            dev = root / ".worktrees/sample"
            key = "TASK-079"

            def command(cwd, *args, ok=True):
                result = subprocess.run(args, cwd=cwd, capture_output=True, encoding="utf8")
                self.assertEqual(result.returncode == 0, ok, result.stdout + result.stderr)
                return result.stdout.strip()

            def git(cwd, *args):
                return command(cwd, "git", *args)

            def manage(cwd, *args, ok=True):
                return command(cwd, sys.executable, "-B", "scripts/manage.py", *args, ok=ok)

            def save(path, text):
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text(text, encoding="utf8")

            def commit(cwd):
                git(cwd, "add", ".")
                git(cwd, "commit", "-qm", "synthetic test")

            git(root, "init", "-qb", "main")
            git(root, "config", "user.name", "Test")
            git(root, "config", "user.email", "test@example.invalid")
            git(root, "config", "commit.gpgsign", "false")
            save(root/".gitignore", ".worktrees/\nscratch/\n")
            for item in ("scripts/manage.py", "scripts/governance.py", "scripts/scopes.py",
                         "management/scopes.json", "management/permissions.json", "contracts/example.json"):
                (root/item).parent.mkdir(exist_ok=True)
                shutil.copyfile(ROOT/item, root/item)
            save(root/"management/workflow.json", json.dumps(dict(dispatch=["csharp"], frozen={})))
            save(root/"modules/control.md", "test")
            for n in [*range(1, 42), 79]:
                task = f"TASK-{n:03}"
                save(root/f"tasks/{task}.md",
                     f"# {task} test\n\n状态 TODO\n优先级 P0\n模块 control\n依赖 -\n工作树 -\n")
            save(root/f"management/orders/{key}.json", json.dumps(dict(
                route="csharp", goal="sample", paths=["dotnet/src/Domain/"], ui=False, reviews=[])))
            commit(root)
            for name in ("control", "csharp"):
                git(root, "worktree", "add", "-qb", "integration/"+name, str(root/".worktrees"/name))
            manage(route, "assign", key, "--lane", "sample", ok=False)
            manage(control, "bind", "control", "--session", "A")
            manage(control, "bind", "csharp", "--session", "B")
            manage(route, "assign", key, "--lane", "sample")
            commit(route)
            manage(route, "open", key)
            manage(control, "bind", key, "--session", "C")
            card = dev/f"tasks/{key}.md"
            save(card, card.read_text(encoding="utf8").replace("状态 ASSIGNED", "状态 REVIEW"))
            save(dev/f"progress/handoffs/{key}.md", "synthetic")
            save(dev/f"reports/{key}/result.md", "test")
            save(dev/"dotnet/src/Domain/test.txt", "offline")
            commit(dev)
            sha = git(dev, "rev-parse", "HEAD")
            save(route/f"progress/handoffs/{key}.md", "synthetic")
            manage(route, "sync")
            commit(route)
            self.assertIn(sha, manage(route, "audit", key))
            manage(route, "accept", key, "--sha", sha, ok=False)
            prefix = f"management/reviews/csharp/{key}/{sha}"
            save(route/(prefix+".md"), "offline test")
            save(route/(prefix+".json"), json.dumps(dict(task=key, reviewer="csharp", sha=sha,
                 checks="sample", result="PASS", untested="live", report=prefix+".md")))
            commit(route)
            manage(route, "accept", key, "--sha", sha)
            save(dev/"dotnet/src/Domain/test.txt", "changed")
            commit(dev)
            manage(route, "accept", key, "--sha", sha, ok=False)
            self.assertEqual(git(route, "status", "--porcelain"), "")
