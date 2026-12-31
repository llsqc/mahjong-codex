"""Explicit local CPU check only. Pass a trusted resident executable as argv[1]."""
import json
import statistics
import tempfile
import subprocess
import sys
import time
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from test_session import SESSION, cli
from src import akagi
from src.manual.turns import example
from src.akagi.resident import ResidentClient


class Native(unittest.TestCase):
    def test_session(self):
        rounds = []
        children = []
        popen = subprocess.Popen

        def launch(*args, **kwargs):
            child = popen(*args, **kwargs)
            children.append(child)
            return child

        class Probe(ResidentClient):
            def decide(self, prefix, key, legal, *, timeout_ms):
                # Inject a real cold deadline after reset, then restore the CLI budget.
                budget = 1 if len(rounds) == 10 else timeout_ms
                start = time.perf_counter()
                try:
                    ref = super().decide(prefix, key, legal, timeout_ms=budget)
                except akagi.AdapterError as exc:
                    rounds.append((key, exc.code, self._process, 0))
                    raise
                elapsed = (time.perf_counter() - start) * 1000
                rounds.append((key, ref, self._process, elapsed))
                return ref

        tmp = tempfile.TemporaryDirectory(dir=Path(__file__).parent)
        self.addCleanup(tmp.cleanup)
        lines = []
        for fmt in ("east_only", "hanchan"):
            doc = example(fmt)
            sample = Path(tmp.name) / f"{fmt}.json"
            sample.write_text(json.dumps(dict(doc, rows=doc["rows"][:2])), encoding="utf8")
            lines.extend([f'file "{sample}"', f"demo {fmt}"])
        lines = lines * 2 + ["demo east_only", "demo hanchan"]
        lines.extend(["reset", "demo hanchan", "demo east_only", "demo hanchan", "q"])
        with patch("src.manual.turns.ResidentClient", Probe), patch("subprocess.Popen", launch):
            code, out = cli(lines, SESSION, "--akagi-worker", sys.argv[1])
        self.assertEqual(code, 0)
        self.assertEqual(len(rounds), 13)
        self.assertEqual(out.count("回退"), 1)
        self.assertIn("timeout", out)
        self.assertEqual(rounds[10][1:3], ("timeout", None))
        self.assertEqual(len(children), 3)
        for child in children:
            self.assertIsNotNone(child.poll())
            self.assertTrue(child.stdin.closed and child.stdout.closed)
        for index, (key, ref, child, ms) in enumerate(rounds):
            seq = 1 if index in (0, 2, 4, 6) else 9
            self.assertEqual(key, f"practice-{index+1}/1/{seq}")
            if index == 10:
                continue
            self.assertEqual(ref.decision_id, key)
            self.assertIs(child, children[0 if index < 10 else 2])
            print(key, round(ms, 2))
        warm = [row[3] for row in rounds[1:10]]
        print("first, warm median/max (ms)",
              *(round(v, 2) for v in (rounds[0][3], statistics.median(warm), max(warm))))


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Pass one trusted local akagi-worker.exe path.")
    unittest.main(argv=sys.argv[:1])
