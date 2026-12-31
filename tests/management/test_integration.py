import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"scripts"))
import integrate as i


class Integration(unittest.TestCase):
    def setUp(self):
        tmp=tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name).resolve()
        self.git=lambda *args:i.git(self.root,*args)
        self.git("init","-q","-b","integration/control")
        self.git("config","user.name","Test")
        self.git("config","user.email","test@example.invalid")
        self.git("config","commit.gpgsign","false")
        (self.root/".gitignore").write_text("*.cache\n.worktrees/\n")
        self.git("add",".gitignore")
        self.git("commit","-qm","base")
        self.base=self.git("rev-parse","HEAD")
        self.parent=self.root/".worktrees"
        self.tree=self.parent/"task"
        self.ref="dev/task-105"
        self.git("worktree","add","-qb",self.ref,str(self.tree))
        (self.tree/"test.txt").write_text("evidence")
        i.git(self.tree,"add","test.txt")
        i.git(self.tree,"commit","-qm","work")
        self.sha=self.git("rev-parse",self.ref)

    def trial(self,check):
        return i.trial(self.root,self.parent,self.base,self.sha,check)

    def test_failure_leaves_controller_clean(self):
        def fail(candidate):
            self.assertTrue((candidate/"test.txt").exists())
            raise ValueError("failed regression")
        with self.assertRaisesRegex(ValueError,"failed regression"):
            self.trial(fail)
        self.assertEqual(self.git("rev-parse","HEAD"),self.base)
        self.assertNotIn("trial-",self.git("worktree","list"))
        i.clean(self.root)

    def test_merge_and_recoverable_archive(self):
        tip=self.trial(lambda root:None)
        self.assertEqual(self.git("rev-parse","HEAD"),self.base)
        self.git("merge","--ff-only",tip)
        args=(self.root,self.tree,"TASK-105",self.sha)
        i.archive(*args,False)
        self.assertTrue(self.tree.exists())
        i.archive(*args,True)
        self.assertFalse(self.tree.exists())
        self.assertEqual(self.git("rev-parse",self.ref),self.sha)
        self.assertEqual(len(list((self.parent/"archives").glob("*.bundle"))),1)

    def test_reject_ignored_dirty_and_unmerged(self):
        args=(self.root,self.tree,"TASK-105",self.sha,True)
        with self.assertRaises(i.subprocess.CalledProcessError):
            i.archive(*args)
        (self.tree/"model.cache").write_text("retain")
        with self.assertRaises(ValueError):
            i.archive(*args)
        self.assertTrue(self.tree.exists())

    def test_transitive_filter(self):
        cfg=dict(profiles={"X":["A"]},offline=["A","B","C"],paths={"src/":["C"]})
        tasks={"X":dict(deps=["A"]),"A":dict(deps=["B","REAL"]),"B":dict(deps=[]),"REAL":dict(deps=[])}
        self.assertEqual(i.plan(cfg,"X",tasks,["src/a"]),["X","A","B","C","management"])
        with self.assertRaises(ValueError):
            i.plan(cfg,"REAL",tasks,[])
