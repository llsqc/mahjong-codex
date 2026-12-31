import sys, unittest, json
from tempfile import TemporaryDirectory
from pathlib import Path
from unittest.mock import patch
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"scripts"))
import manage as m

class WorktreeSync(unittest.TestCase):
    def setUp(self):
        tmp=TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name).resolve()
        self.tree=self.root/".worktrees"/"hand"
        self.key="TASK-011"
        self.task={self.key:dict(state="ASSIGNED",lane="hand")}
        self.branch="dev/task-011"
        self.dirty=False
        for root,state in ((self.root,"ASSIGNED"),(self.tree,"BLOCKED")):
            for rel in ("tasks","progress/handoffs"):
                (root/rel).mkdir(parents=True)
            (root/"tasks/TASK-011.md").write_text(
                f"# TASK-011 sample\n\n状态 {state}\n优先级 P0\n模块 vision\n依赖 -\n工作树 hand\n{state} notes\n",
                encoding="utf8")
            (root/"progress/handoffs/TASK-011.md").write_text("handoff",encoding="utf8")
        patches=patch.multiple(m,R=self.root,git=self.git)
        patches.start()
        self.addCleanup(patches.stop)

    def git(self,*args):
        if args[0]=="worktree":
            return f"worktree {self.tree}\nHEAD abc\nbranch refs/heads/{self.branch}"
        if "rev-parse" in args:
            return "abc"
        return " M file" if self.dirty else ""

    def test_sync_preserves_main_notes(self):
        changes=list(m.worktree_states(self.task))
        self.assertEqual(changes[0][1],"BLOCKED")
        m.sync_states(self.task,changes)
        body=m.read("tasks/TASK-011.md")
        self.assertIn("状态 BLOCKED",body)
        self.assertIn("ASSIGNED notes",body)

    def test_dirty_and_wrong_branch(self):
        self.dirty=True
        with self.assertRaisesRegex(SystemExit,"未提交"):
            m.sync_states(self.task,list(m.worktree_states(self.task)))
        self.assertIn("状态 ASSIGNED",m.read("tasks/TASK-011.md"))
        self.branch="dev/task-012"
        with self.assertRaisesRegex(SystemExit,"分支不符"):
            list(m.worktree_states(self.task))

    def test_no_automatic_acceptance_or_reopening(self):
        path=self.tree/"tasks/TASK-011.md"
        path.write_text(m.read(path).replace("BLOCKED","DONE"),encoding="utf8")
        with self.assertRaisesRegex(SystemExit,"总控"):
            list(m.worktree_states(self.task))
        self.task[self.key]["state"]="DONE"
        self.assertEqual(list(m.worktree_states(self.task)),[])

    def test_missing_handoff(self):
        (self.root/"progress/handoffs/TASK-011.md").unlink()
        with self.assertRaisesRegex(SystemExit,"主线交接"):
            m.sync_states(self.task,list(m.worktree_states(self.task)))

    def test_clone_without_local_tree(self):
        with patch.object(m,"git",return_value="worktree /elsewhere"):
            self.assertEqual(list(m.worktree_states(self.task)),[])

class Management(unittest.TestCase):
    def test_ledger(self):
        tasks=m.load()
        self.assertGreaterEqual(len(tasks),41)
        self.assertEqual(len(tasks),m.render(tasks).count("](TASK-"))
    def test_cycle(self):
        orig=m.read
        def broken(p):
            txt=orig(p)
            if Path(p).name=="TASK-001.md":
                return txt.replace("依赖 -","依赖 TASK-001")
            return txt
        with patch.object(m,"read",broken), self.assertRaisesRegex(SystemExit,"循环依赖"):
            m.load()
    def test_sample(self):
        m.check_sample()
    def test_stale(self):
        x=json.loads(m.read("contracts/example.json"))
        x["answer"]["decision_id"]="old"
        with patch.object(m,"read",return_value=json.dumps(x)), self.assertRaisesRegex(SystemExit,"过期"):
            m.check_sample()
