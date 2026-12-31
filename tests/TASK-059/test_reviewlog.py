import json
from dataclasses import replace
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest import TestCase

from src.decision import Decision
from src.domain import Action, Answer, Reference, State
from src.replay import Replay
from src.replay.simulation import snapshot
from src.replay.simulation.scenarios import scenario
from src.replay.reviewlog import ReviewLog
from src.replay.reviewlog.__main__ import synthetic


SECRET = "account-private"
ID = SECRET + "/hand-private/9"
A = Action(dict(id="private-a", kind="discard", tile="9m", tsumogiri=True))
B = Action(dict(id="private-b", kind="discard", tile="6s", tsumogiri=False))
REF = Reference(dict(decision_id=ID, action_id=A.id, ranked=[A.id]))
ANSWER = Answer(dict(decision_id=ID, action_id=B.id, reason="secret-reason",
                     fact_ids=["private-fact"]))
FINAL = Decision(ID, "cloud", B, "private-repair", None, 100, A, False)


def state():
    fixture = Path("contracts/example.json").read_text(encoding="utf8")
    return State(dict(json.loads(fixture)["state"], rule_profile="private-rule"))


class ReviewTests(TestCase):
    def setUp(self):
        self.log = ReviewLog()
        self.log.begin(ID, state(), [A, B], cutoff_ms=200)

    def row(self):
        return self.log.report()["turns"][-1]

    def test_reordered_duplicates(self):
        for _ in range(2):
            self.log.begin(ID, state(), [B, A], cutoff_ms=200)
            self.log.played(ID, A)
            self.log.finish(FINAL, corrected=True)
            self.log.returned(ANSWER, 90)
            self.log.reference(REF)
        r = self.log.report()
        self.assertEqual(r["total"], 1)
        for name in ("disagree", "player_changed", "corrected"):
            self.assertEqual(r["rates"][name], dict(count=1, denominator=1, rate=1))
        self.assertEqual(self.row()["returned_ms"], 90)
        self.assertEqual(self.row()["elapsed_ms"], 100)

    def test_unknown_despite_display_and_agrees_flag(self):
        self.log.finish(replace(FINAL, reference=None, agrees=True))
        self.log.played(ID, B)
        for name in ("codex", "akagi", "corrected", "disagree"):
            self.assertIsNone(self.row()[name])
        self.assertFalse(self.row()["player_changed"])
        self.assertIsNone(self.log.report()["rates"]["agree"]["rate"])

    def test_cutoff_and_timeout(self):
        self.log.returned(ANSWER, 200)
        self.log.finish(replace(FINAL, source="fallback", action=A,
                                fallback_reason="timeout", elapsed_ms=210))
        self.assertTrue(self.row()["late"])
        self.assertIsNone(self.row()["codex"])
        self.assertTrue(self.row()["fallback"])
        self.assertTrue(self.row()["timeout"])

    def test_fallback_excluded_even_with_response(self):
        self.log.returned(ANSWER, 90)
        self.log.finish(replace(FINAL, source="fallback", action=A, fallback_reason="invalid"))
        self.assertIsNone(self.row()["disagree"])
        self.assertEqual(self.row()["codex"]["tile"], "6s")
        self.assertFalse(self.row()["timeout"])

    def test_late_after_cancel_both_orders(self):
        cancel = replace(FINAL, source="none", action=None, fallback_reason="cancelled")
        self.log.returned(ANSWER, 101)
        self.log.finish(cancel)
        other = ReviewLog()
        other.begin(ID, state(), [A, B])
        other.finish(cancel)
        other.returned(ANSWER, 101)
        self.assertEqual(self.log.report(), other.report())
        self.assertTrue(self.row()["cancelled"])
        self.assertIsNone(self.row()["codex"])
        self.assertIsNone(self.row()["displayed"])

    def test_conflicts_atomic(self):
        self.log.reference(REF)
        with self.assertRaises(ValueError):
            self.log.finish(replace(FINAL, reference=B))
        self.assertIsNone(self.row()["source"])
        self.log.finish(FINAL)
        with self.assertRaises(ValueError):
            self.log.finish(replace(FINAL, elapsed_ms=101))
        self.assertEqual(self.row()["elapsed_ms"], 100)

    def test_sealed_and_retired(self):
        self.log.finish(FINAL)
        old = self.row()
        for key in (SECRET + "/hand-private/10", SECRET + "/new/1", "other/new/1"):
            self.log.begin(key, state(), [A, B])
            with self.assertRaises(ValueError):
                self.log.returned(ANSWER, 50)
            with self.assertRaises(ValueError):
                self.log.begin(ID, state(), [A, B])
        rows = self.log.report()["turns"]
        self.assertEqual(rows[0], old)
        self.assertEqual(len({r["decision_id"] for r in rows}), 4)
        self.assertIsNone(rows[-1]["source"])

    def test_reject_unobserved_or_illegal(self):
        fake = Action(dict(A.to_dict(), tile="7z"))
        with self.assertRaises(ValueError):
            self.log.played(ID, fake)
        with self.assertRaises(ValueError):
            self.log.finish(replace(FINAL, action=fake))
        with self.assertRaises(ValueError):
            self.log.returned(Answer(dict(ANSWER.to_dict(), action_id="unknown")), 1)
        with self.assertRaises(ValueError):
            self.log.finish(FINAL, corrected="private")
        self.assertIsNone(self.row()["player"])

    def test_full_signature_and_agreement(self):
        s = state().to_dict()
        s["hand"][0] = "9m"
        handcut = Action(dict(A.to_dict(), id="hand", tsumogiri=False))
        log = ReviewLog()
        log.begin(ID, State(s), [A, handcut])
        log.returned(Answer(dict(ANSWER.to_dict(), action_id=A.id)), 20)
        log.finish(replace(FINAL, action=A), corrected=False)
        log.played(ID, Action(dict(handcut.to_dict(), id="other")))
        row = log.report()["turns"][0]
        self.assertTrue(row["agree"])
        self.assertTrue(row["player_changed"])
        self.assertFalse(row["corrected"])

    def test_export_allowlist_and_explicit_creation(self):
        with TemporaryDirectory() as root:
            path = Path(root, "log.json")
            self.log.returned(ANSWER, 10)
            self.log.finish(replace(FINAL, source="fallback", action=A,
                                    fallback_reason="private-error"))
            self.log.played(ID, B)
            report = self.log.report()
            report["turns"][0]["player"]["tile"] = "future"
            self.assertEqual(list(path.parent.iterdir()), [])
            self.log.export(path)
            data = path.read_text(encoding="utf8")
            self.assertEqual(json.loads(data), self.log.report())
            for value in ("private", "secret", "future", "7z", "state", "request",
                          "hand", "events", "raw", "fact_ids", "ranked", "reason", "scores"):
                self.assertNotIn(value, data)
            with self.assertRaises(FileExistsError):
                self.log.export(path)
            with self.assertRaises(ValueError):
                self.log.export("//invalid/share/test.json")

    def test_no_observations(self):
        r = self.log.report()
        self.assertEqual(r["total"], 1)
        self.assertEqual(r["missing_codex"], 1)
        self.assertTrue(all(v["denominator"] == 0 for v in r["rates"].values()))

    def test_hidden_and_future_invariance(self):
        def checkpoint(hidden, future):
            replay = Replay(SECRET, 0, "east_only")
            rows = iter(scenario("east_only"))
            replay.append(next(rows))
            opening = next(rows)
            opening["tehais"][2] = [hidden] * 13
            replay.append(opening)
            prefix = replay.append(next(rows))
            log = ReviewLog()
            action = Action(dict(A.to_dict(), tile="4m"))
            log.begin(prefix.decision_id, snapshot(prefix), [action])
            log.reference(Reference(dict(decision_id=prefix.decision_id,
                                         action_id=A.id, ranked=[A.id])))
            before = log.report()
            replay.append(dict(next(rows), pai=future))
            self.assertEqual(before, log.report())
            return before

        first = checkpoint("7p", "1m")
        self.assertEqual(first, checkpoint("8p", "3m"))
        for tile in ("7p", "8p", "1m", "3m"):
            self.assertNotIn(tile, json.dumps(first))

    def test_invalid_delivery_rejected(self):
        self.log.returned(ANSWER, 10)
        for result in (replace(FINAL, elapsed_ms=200), replace(FINAL, action=A),
                       replace(FINAL, source="fallback", fallback_reason="invalid")):
            with self.assertRaises(ValueError):
                self.log.finish(result)
        self.assertIsNone(self.row()["source"])

    def test_044_projected_replay(self):
        report = synthetic().report()
        self.assertEqual(report["total"], 42)
        self.assertEqual(report["missing_codex"], 42)
        self.assertEqual(report["rates"]["disagree"]["denominator"], 0)
        self.assertEqual(report["rates"]["player_changed"],
                         dict(count=14, denominator=40, rate=0.35))
        for name in ("fallback", "timeout", "cancelled"):
            self.assertEqual(report["rates"][name]["count"], 2)
        self.assertEqual(report["late_count"], 4)
        self.assertTrue(all(row["player"] for row in report["turns"]))
