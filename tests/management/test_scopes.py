import sys
import unittest
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/"scripts"))
import scopes


class Governance(unittest.TestCase):
    def setUp(self):
        self.reg,self.roles=scopes.policy(ROOT)

    def test_routes(self):
        for n in (79,99,200,299):
            self.assertEqual(scopes.owner(self.reg,f"TASK-{n:03}"),"csharp")
        self.assertEqual(scopes.owner(self.reg,"TASK-100"),"control")

    def test_branch(self):
        for b in ("main","dev/task-079","integration/control"):
            with self.assertRaises(ValueError):
                scopes.authorize(self.reg,self.roles,"csharp",b,"sync")

    def test_delegation(self):
        args=(self.reg,self.roles,"csharp","integration/csharp","assign")
        scopes.authorize(*args,"TASK-081")
        with self.assertRaises(ValueError):
            scopes.authorize(*args,"TASK-100")

    def test_overlap(self):
        for ranges,paths in [([[99,101]],["extra/"]),([[500,501]],["DotNet/UI/"])]:
            self.reg["extra"]=dict(role="subcontroller",ranges=ranges,paths=paths)
            with self.assertRaises(ValueError):
                scopes.validate(self.reg,self.roles)

    def test_boundaries(self):
        for path in ("tasks/TASK-100.md","management/scopes.json","src/file","AGENTS.md",".gitignore"):
            self.assertFalse(scopes.allowed(self.reg,"csharp","TASK-080",path))
        self.assertTrue(scopes.allowed(self.reg,"csharp","TASK-079",".gitignore"))
        self.assertFalse(scopes.allowed(self.reg,"control","TASK-100","dotnet/file"))
        self.assertTrue(scopes.allowed(self.reg,"csharp","TASK-080","migration/export/a.py"))
