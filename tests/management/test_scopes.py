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

    def test_explicit_delegation_policy(self):
        policy=self.roles["delegation"]
        self.assertEqual(policy["default"],"no_dispatch")
        self.assertEqual(policy["dispatch_requires"],"explicit_user_authorization_to_l2")
        self.assertEqual(policy["controller_direct_edit"],"explicit_user_instruction_only")
        self.assertEqual(policy["scope"],"current_request_only")
        self.assertIs(policy["resume_on_restore"],False)
        self.assertIs(policy["allow_skip_level"],False)
        self.assertEqual(policy["implementation_owner"],"subcontroller")
        for action in ("assign","open"):
            with self.assertRaisesRegex(ValueError,"out of scope"):
                scopes.authorize(self.reg,self.roles,"control","integration/control",action,"TASK-100")
            scopes.authorize(self.reg,self.roles,"csharp","integration/csharp",action,"TASK-081")
        self.assertEqual(self.roles["developer"],[])
        for action in ("audit","plan","merge","accept"):
            scopes.authorize(self.reg,self.roles,"control","integration/control",action)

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
