import sys, unittest, json
from pathlib import Path
from unittest.mock import patch
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"scripts"))
import manage as m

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
