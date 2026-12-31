import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import Mock

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import governance as g
import manage
import restore_home
import scopes


class Governance(unittest.TestCase):
    def setUp(self):
        self.reg, self.roles = scopes.policy(ROOT)
        self.tasks = manage.load(ROOT)
        self.rules, _ = g.policy(ROOT, self.reg, self.tasks)
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.orders = self.root / "management/orders"
        self.orders.mkdir(parents=True)
        (self.orders.parent / "workflow.json").write_text(json.dumps(self.rules), encoding="utf8")
        self.key = "TASK-099"
        self.order = dict(route="csharp", goal="offline", paths=["dotnet/src/Domain/"],
                          ui=False, reviews=["qa"])

    def write_order(self, key, **updates):
        (self.orders / (key + ".json")).write_text(json.dumps(self.order | updates), encoding="utf8")
        return g.policy(self.root, self.reg, self.tasks)

    def test_frozen_even_when_dispatch_enabled(self):
        self.rules["dispatch"] = ["csharp"]
        for action in ("assign", "open", "merge", "accept", "archive", "bind"):
            with self.assertRaisesRegex(ValueError, "冻结"):
                g.gate(self.rules, {self.key: self.order}, "csharp", self.key, action)

    def test_pause_missing_and_valid_order(self):
        key = "TASK-229"
        with self.assertRaisesRegex(ValueError, "暂停"):
            g.gate(dict(dispatch=[], frozen={}), {}, "csharp", key, "assign")
        allowed = dict(dispatch=["csharp"], frozen={})
        with self.assertRaisesRegex(ValueError, "委托"):
            g.gate(allowed, {}, "csharp", key, "assign")
        g.gate(allowed, {key:self.order}, "csharp", key, "assign")

    def test_disabled_and_wrong_branch(self):
        reg = self.reg
        reg["features"]["enabled"] = False
        with self.assertRaisesRegex(ValueError, "disabled"):
            scopes.authorize(reg, self.roles, "features", "integration/features", "assign", "TASK-400")
        with self.assertRaises(ValueError):
            scopes.authorize(reg, self.roles, "csharp", "dev/task-099", "accept", "TASK-099")
        with self.assertRaises(ValueError):
            g.current(lambda *args: "management/workflow.json", "csharp")

    def test_boundaries(self):
        self.write_order(self.key)
        for path in ("dotnet/src/Decision/a.cs", "dotnet/src/Domain/../Decision/",
                     "management/workflow.json", "dotnet/src/Domain/.git/"):
            with self.assertRaises(ValueError):
                self.write_order(self.key, paths=[path])
        self.assertFalse(scopes.allowed(self.reg, "control", "TASK-126", "tests/TASK-127/a"))
        self.assertTrue(scopes.allowed(self.reg, "features", "TASK-400", "dotnet/src/Decision/a.cs"))

    def test_write_conflict(self):
        self.write_order(self.key)
        self.tasks["TASK-229"] = dict(state="TODO")
        with self.assertRaisesRegex(ValueError, "冲突"):
            self.write_order("TASK-229", paths=["dotnet/src/Domain/file.cs"])

    def test_ui_and_independence(self):
        with self.assertRaisesRegex(ValueError, "视觉"):
            self.write_order(self.key, ui=True)
        with self.assertRaisesRegex(ValueError, "独立"):
            self.write_order(self.key, reviews=["csharp"])

    def test_audit_card_and_scope(self):
        files = ["tasks/TASK-099.md", "progress/handoffs/TASK-099.md", "reports/TASK-099/result.md",
                 "dotnet/src/Domain/a.cs"]
        g.check_paths(self.reg, "csharp", self.key, self.order, files)
        for bad in (files[1:], files + ["dotnet/src/Parity/b.cs"]):
            with self.assertRaises(ValueError):
                g.check_paths(self.reg, "csharp", self.key, self.order, bad)

    def test_pinned_independent_acceptance(self):
        sha = "a" * 40
        def git(action, spec):
            reviewer = spec.split(":")[0].split("/")[-1]
            if spec.endswith(".md"):
                return "record"
            return json.dumps(dict(task=self.key, sha=sha, reviewer=reviewer, result="PASS",
                                   checks="suite", untested="live", report=spec.split(":")[1][:-5]+".md"))
        calls = Mock(side_effect=git)
        g.evidence(calls, self.key, sha, "csharp", self.order)
        self.assertEqual(calls.call_count, 4)
        with self.assertRaises(ValueError):
            g.evidence(git, self.key, "b" * 40, "csharp", self.order)

    def test_session_hierarchy_and_recovery(self):
        trees = self.root / ".worktrees"
        for name in ("control", "csharp"):
            (trees / name).mkdir(parents=True)
            (trees / name / ".git").touch()
        def git(*args):
            if args[0] == "diff":
                return ""
            return "integration/" + (Path(args[1]).name if args[0]=="-C" else "control")
        def run(action, slot, token):
            g.sessions(trees, self.reg, {}, self.rules, git, lambda root:{}, action, slot, token)
        with self.assertRaises(ValueError):
            run("bind", "csharp", "b")
        run("bind", "control", "a")
        with self.assertRaises(ValueError):
            run("bind", "csharp", "a")
        run("bind", "csharp", "b")
        with self.assertRaises(ValueError):
            run("unbind", "control", "a")
        run("unbind", "csharp", "b")
        run("unbind", "control", "a")
        self.assertEqual(g.read(self.root/"scratch/session-bindings.json"), {})

    def test_unsynced_policy_stops_recovery(self):
        def show(ref, path):
            if path.endswith("scopes.json"):
                return json.dumps(self.reg)
            if path.endswith("permissions.json"):
                return json.dumps(self.roles)
            return ref
        with self.assertRaisesRegex(SystemExit, "Unsynced governance"):
            restore_home.recovery_lanes(show, lambda ref: [])

    def test_handover_detects_local_only_commit(self):
        def git(*args):
            if args[0] == "worktree":
                return "worktree /repo\nHEAD abc\nbranch refs/heads/main"
            if args[0] == "for-each-ref":
                return "refs/remotes/origin/main"
            if args[0] == "rev-list":
                return "0\t1"
            return ""
        with self.assertRaisesRegex(ValueError, "main"):
            g.handover(git)

    def test_restore_enabled_only_and_lane_conflict(self):
        self.reg["features"]["enabled"] = True
        self.reg["visual"]["enabled"] = False
        def show(ref, path):
            if path.startswith("management/"):
                return json.dumps(self.reg if path.endswith("scopes.json") else self.roles)
            return "\n"*6 + "工作树 " + lane
        lane = "feature-one"
        active = lambda ref: ["TASK-400"] if ref.endswith("features") else []
        plan = restore_home.recovery_lanes(show, active)
        self.assertNotIn("visual", plan)
        self.assertEqual(plan[lane], "dev/task-400")
        self.assertEqual(plan["features"], "integration/features")
        lane = "joint"
        with self.assertRaises(SystemExit):
            restore_home.recovery_lanes(show, active)
