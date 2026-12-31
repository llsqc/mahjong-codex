import unittest
from types import SimpleNamespace
from unittest.mock import Mock, patch

from src.decision.pipeline import CASES, FORMATS, cpu_reference, run_case
from src.domain import Reference


def reference(prefix, legal, *, deadline, cancel):
    key = legal.require_complete()[0].id
    return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))


class Pipeline(unittest.TestCase):
    def test_formats_and_lifecycle(self):
        ids = set()
        for fmt in FORMATS:
            for case in CASES:
                with self.subTest(fmt=fmt, case=case):
                    provider = Mock(side_effect=reference)
                    result = run_case(fmt, case, provider)
                    self.assertTrue(result["ok"], result)
                    ids.add(result["decision_id"])
                    self.assertEqual(result["review"]["match_format"], fmt)
                    self.assertEqual(result["requests"], int(case != "missing"))
                    if case == "missing":
                        provider.assert_not_called()
                        self.assertIsNone(result["reference_wall_ms"])
                        continue
                    provider.assert_called_once()
                    prefix, legal = provider.call_args.args
                    self.assertEqual(prefix.decision_id, result["decision_id"])
                    self.assertEqual(prefix.opening.round_number, 4)
                    self.assertEqual(prefix.opening.round_wind, "E" if fmt == "east_only" else "S")
                    self.assertTrue(all(e.payload["tile"] is None for e in prefix.events
                                        if e.kind == "draw" and e.actor != prefix.opening.self))
                    self.assertGreaterEqual(result["endgame"], len(legal.actions))
                    self.assertEqual(result["virtual_ms"], {"timeout": 4500, "cancel": 125}.get(case))
                    if case == "normal":
                        self.assertEqual(result["review"]["source"], "simulated_codex")
                        self.assertIn("向听", result["reason"])
                    elif case == "timeout":
                        self.assertTrue(result["review"]["fallback"])
                    else:
                        self.assertTrue(provider.call_args.kwargs["cancel"].is_set())
                        self.assertEqual(result["reason"], "")
        self.assertEqual(len(ids), 8)

    def test_rejected_reference(self):
        for key, action in (("old/1/9", "a0"), ("east_only-normal/1/9", "bogus")):
            provider = Mock(return_value=Reference(dict(decision_id=key, action_id=action,
                                                       ranked=[action])))
            result = run_case("east_only", "normal", provider)
            self.assertFalse(result["ok"])
            self.assertEqual(result["requests"], 0)
            self.assertEqual(result["review"]["code"], "missing_reference")
            self.assertEqual(result["same_turn"], key == result["decision_id"])

    def test_search_is_optional(self):
        pool = Mock()
        pool.poll.return_value = SimpleNamespace(result=SimpleNamespace(status="running"))
        for failure in (None, RuntimeError("closed")):
            pool.submit.side_effect = failure
            result = run_case("hanchan", "timeout", reference, pool=pool)
            self.assertTrue(result["ok"])
            self.assertEqual(result["search"], "unavailable" if failure else "running")
            self.assertEqual((result["cutoff_ms"], result["end_ms"]), (4500, 5000))
        pool.poll.assert_called_once_with(1)
        pool.cancel.assert_called_once_with(1)

    @patch("src.akagi.decide", side_effect=lambda p, key, legal, **kw:
           reference(p, legal, deadline=0, cancel=kw["cancel"]))
    @patch("pathlib.Path.is_file", return_value=True)
    def test_explicit_worker(self, exists, decide):
        for path in ("other.exe", "//host/share/akagi-worker.exe"):
            with self.assertRaises(ValueError):
                cpu_reference(path)
        self.assertTrue(run_case("east_only", "normal", cpu_reference("akagi-worker.exe"))["ok"])
        decide.assert_called_once()
        args, options = decide.call_args
        self.assertEqual(args[0].decision_id, args[1])
        self.assertTrue(0 < options["timeout_ms"] <= 4500)
