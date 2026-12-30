import json
import unittest
from pathlib import Path

from src.domain import Answer, Request
from src.metrics import Metrics


FIXTURE = Path(__file__).resolve().parents[2] / "contracts/example.json"


def cloud(i, action="a", fmt="hanchan"):
    data = json.loads(FIXTURE.read_text(encoding="utf8"))
    key = f"private-account/hand/{i}"
    data["decision_id"] = data["akagi"]["decision_id"] = data["answer"]["decision_id"] = key
    data["state"]["match_format"] = fmt
    data["answer"].update(action_id=action, reason="private-text")
    data["facts"]["f1"] = "private-fact"
    return dict(decision_id=key, client="steam", match_format=fmt, detected=True,
                source="cloud", request=Request.from_fixture(data), answer=Answer(data["answer"]),
                first_ms=100, complete_ms=5000, legal=True, reason_valid=True)


class MetricsTests(unittest.TestCase):
    def setUp(self):
        self.m = Metrics(27, "frames")

    def test_replay_checkpoint_id(self):
        from src.replay import Replay
        data = json.loads(FIXTURE.read_text(encoding="utf8"))
        frame = Replay("run", 0).append(dict(
            type="start_kyoku", tehais=[["1m","2m","3m","4m","5m","6m","3p",
                                      "4p","5p","6s","7s","P","P"], [], [], []],
            dora_marker="2p"))
        data["decision_id"] = data["akagi"]["decision_id"] = frame.decision_id
        request = Request.from_fixture(data)
        self.assertTrue(self.m.record(frame.decision_id, "steam", request.state.match_format,
                                      detected=True, request=request, error="timeout"))

    def test_no_samples(self):
        report = self.m.report()
        for client in ("steam", "web"):
            for fmt in ("east_only", "hanchan", "unknown"):
                group = report["groups"][client][fmt]
                self.assertEqual(group["opportunities"], 0)
                self.assertEqual(set(group["rates"].values()), {None})
                for stage in group["latency"].values():
                    self.assertEqual(stage, dict(n=0, median_ms=None, p95_ms=None))

    def test_failed_denominator_and_comparison(self):
        self.m.record(**cloud(1))
        self.m.record(**cloud(2, "b"))
        self.m.record(**dict(cloud(3, "b"), source="fallback", fallback_reason="timeout",
                             expired_result=True))
        self.m.record("x/h/4", "steam", "hanchan", detected=False)
        self.m.record("x/h/5", "steam", "hanchan", detected=True, error="recognition")
        self.m.record("x/h/6", "steam", "hanchan", detected=True, error="timeout",
                      fallback_reason="unavailable")
        self.m.record("x/h/7", "web", "unknown", detected=True, error="cancelled")
        self.m.record(**dict(cloud(8, fmt="east_only"), client="web"))
        report = self.m.report()
        self.assertEqual(report["overall"]["opportunities"], 8)
        self.assertEqual(report["groups"]["web"]["east_only"]["rates"]["success"], 1)
        self.assertEqual(report["groups"]["web"]["hanchan"]["opportunities"], 0)
        group = report["groups"]["steam"]["hanchan"]
        self.assertEqual(group["opportunities"], 6)
        for key, n in dict(missed=1, failed=3, success=3, cloud_success=2,
                           fallback=2, fallback_success=1, missing_reference=3,
                           timeout=1, cloud_timeout=1, error=3, expired_result=1,
                           expired_display=0).items():
            self.assertEqual(group["rates"][key], n / 6, key)
        self.assertEqual(group["counts"]["comparable"], 2)
        self.assertEqual(group["rates"]["agreement"], .5)
        self.assertEqual(group["rates"]["disagreement"], .5)

    def test_nearest_rank_and_failed_timings(self):
        for i in range(20, 0, -1):
            self.m.record(f"x/h/{i}", "web", "east_only", detected=True,
                          stages={"cloud": i, "local": 0}, error="timeout")
        group = self.m.report()["overall"]
        self.assertEqual(group["latency"]["cloud"], dict(n=20, median_ms=10.5, p95_ms=19))
        self.assertEqual(group["latency"]["local"]["p95_ms"], 0)
        self.assertIsNone(group["latency"]["complete"]["p95_ms"])
        self.m.record(**dict(cloud(21), stages={"cloud": 999}))
        self.assertEqual(self.m.report()["overall"]["latency"]["cloud"]["p95_ms"], 20)

    def test_deadline_and_quality(self):
        for i, overrides in enumerate([
            dict(deadline_ms=5001), dict(deadline_ms=5000), dict(complete_ms=5001),
            dict(stale=True), dict(legal=False), dict(error="wrong_hand"),
            dict(complete_ms=None, reason_valid=False), dict(reason_valid=False),
        ]):
            self.m.record(**dict(cloud(i), **overrides))
        group = self.m.report()["overall"]
        self.assertEqual(group["counts"]["success"], 1)
        self.assertEqual(group["counts"]["timeout"], 2)
        self.assertEqual(group["counts"]["expired_display"], 2)
        self.assertEqual(group["counts"]["illegal_display"], 1)
        self.assertEqual(group["latency"]["complete"]["n"], 7)
        self.assertEqual(group["latency"]["complete"]["p95_ms"], 5001)
        self.assertEqual(group["latency"]["first_legal"]["n"], 6)

    def test_domain_rejection_and_fallback(self):
        self.m.record(**cloud(1, "unknown"))
        self.m.record(**dict(cloud(2), answer=cloud(1)["answer"]))
        self.m.record(**dict(cloud(3, "unknown"), source="fallback", fallback_reason="invalid"))
        event = cloud(4)
        event["answer"] = Answer(dict(event["answer"].to_dict(), fact_ids=["nonexistent"]))
        self.m.record(**event)
        group = self.m.report()["overall"]
        for key, n in dict(success=1, illegal_result=2, illegal_display=1,
                           expired_display=1, error=4, comparable=0).items():
            self.assertEqual(group["counts"][key], n)
        self.assertIsNone(group["rates"]["agreement"])

    def test_privacy_retry_and_conflict(self):
        event = dict(cloud(1), stages={"capture": 5, "complete": 1, "account": "private"},
                     credentials="private-token", pixels=b"private", payload={"id": "private"})
        self.assertTrue(self.m.record(**event))
        self.assertFalse(self.m.record(**dict(event, pixels=None)))
        with self.assertRaisesRegex(ValueError, "conflicting_decision"):
            self.m.record(**dict(event, client="web"))
        report = self.m.report()
        self.assertNotIn("private", json.dumps(report, ensure_ascii=False, allow_nan=False))
        self.assertEqual(report["overall"]["opportunities"], 1)
        row = report["decisions"][0]
        self.assertEqual(row["ms"], dict(capture=5, first_legal=100, complete=5000))
        row["ms"].clear()
        self.assertFalse(self.m.record(**event))

    def test_fifty_opportunities_with_short_deadline(self):
        for i in range(47):
            self.m.record(**cloud(i))
        self.m.record("x/h/47", "steam", "hanchan", detected=False)
        for i in (48, 49):
            self.m.record(f"x/h/{i}", "steam", "hanchan", detected=True,
                          source="fallback", first_ms=0, complete_ms=1000,
                          deadline_ms=1001 if i == 48 else 1000,
                          fallback_reason="short_time", legal=True, reason_valid=True)
        group = self.m.report()["groups"]["steam"]["hanchan"]
        self.assertEqual(group["rates"]["success"], 48 / 50)
        self.assertEqual(group["rates"]["cloud_success"], 47 / 50)
        self.assertEqual(group["rates"]["fallback"], 2 / 50)
        self.assertEqual(group["rates"]["expired_display"], 1 / 50)
        self.assertEqual(group["counts"]["comparable"], 47)

    def test_bad_data_is_atomic(self):
        for overrides in [dict(client="private"), dict(error="private"), dict(detected=1),
                          dict(match_format="east_only"), dict(decision_id="x/h/9"),
                          dict(first_ms=-1), dict(first_ms=5001), dict(stages={"local": True}),
                          dict(stages={"cloud": float("nan")}), dict(deadline_ms="private"),
                          dict(source="fallback"), dict(answer={"reason": "private"})]:
            with self.subTest(overrides=overrides), self.assertRaisesRegex(ValueError, "invalid_metrics"):
                self.m.record(**dict(cloud(1), **overrides))
        self.assertEqual(self.m.report()["overall"]["opportunities"], 0)
