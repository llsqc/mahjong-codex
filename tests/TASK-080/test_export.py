import hashlib
import json
import unittest
from copy import deepcopy

from migration.export.__main__ import BASE, DEST, NORMAL, dump, evaluate, generate
from migration.export.cases import FORMATS


class Baseline(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.files = {p.name: p.read_bytes() for p in DEST.glob("*.json")}
        cls.manifest = json.loads(cls.files["manifest.json"])
        cls.records = [case for entry in cls.manifest["modules"]
                       for case in json.loads(cls.files[entry["file"]])]
        cls.index = {case["id"]: case for case in cls.records}

    def expected(self, key):
        return self.index[key]["expected"]

    def test_manifest(self):
        self.assertEqual(self.manifest["baseline"], BASE)
        self.assertTrue(self.manifest["synthetic"])
        self.assertTrue(self.manifest["known_gaps"])
        self.assertEqual(self.manifest["count"], 53)
        self.assertEqual(len(self.records), len(self.index))
        self.assertEqual(len(self.records), self.manifest["count"])
        self.assertEqual(len(self.files), len(self.manifest["modules"]) + 1)
        for entry in self.manifest["modules"]:
            raw = self.files[entry["file"]]
            self.assertEqual(entry["sha256"], hashlib.sha256(raw).hexdigest())
            self.assertEqual(len(json.loads(raw)), entry["count"])
            for record in json.loads(raw):
                self.assertEqual(record["module"], entry["module"])
                self.assertEqual(record["baseline"], BASE)
                self.assertEqual(record["normalization"], NORMAL)
                self.assertTrue(record["tags"] and record["source"])

    def test_byte_stability(self):
        for export in (generate(), generate()):
            self.assertEqual(export.keys(), self.files.keys())
            for name, raw in export.items():
                self.assertNotIn(b"\r", raw)
                self.assertEqual(raw, self.files[name], name)

    def test_replay_serialized_inputs(self):
        for case in self.records:
            with self.subTest(case=case["id"]):
                result = evaluate(case["module"], case["input"])
                self.assertEqual(dump(result), dump(case["expected"]))

    def test_v1(self):
        legacy = self.expected("domain.legacy")
        self.assertNotIn("answer", legacy["request"])
        self.assertIsNone(legacy["request"]["state"]["remaining"])
        self.assertEqual(self.expected("domain.unknown")["request"]["state"]["match_format"], "unknown")
        self.assertEqual(self.expected("domain.bad_id"), {"error": "decision_id"})

    def test_tiles(self):
        self.assertEqual(self.expected("shanten.pairs")["chiitoitsu"], -1)
        self.assertEqual(self.expected("shanten.orphans")["kokushi"], 0)
        self.assertEqual(self.expected("shanten.regular_red")["regular"], 0)
        self.assertEqual(self.expected("shanten.fifth_copy"), {"error": "tile_count"})
        red = self.expected("ukeire.red_quota")
        self.assertNotIn("0m", red["draws"])
        self.assertEqual(red["visible"]["5m"], 2)
        self.assertEqual(red["ukeire"]["improvements"], [["5s", 4], ["8s", 4]])
        called = self.expected("ukeire.called_once")
        self.assertEqual(called["visible"]["1m"], 4)
        self.assertNotIn("1m", called["draws"])
        self.assertIsNone(called["ukeire"]["shanten"]["kokushi"])

    def test_order_and_rejections(self):
        calls = self.expected("actions.calls_red")
        self.assertTrue(calls["complete"])
        self.assertEqual([a["kind"] for a in calls["actions"]],
                         ["pon", "chi", "chi", "pon", "chi", "daiminkan", "pass"])
        self.assertEqual(calls["actions"][0]["consumed"], ["0m", "5m"])
        self.assertEqual(self.expected("actions.missing_buttons")["reasons"], ["buttons"])
        self.assertIn("tsumo", [a["kind"] for a in self.expected("actions.win")["actions"]])
        self.assertEqual(self.expected("actions.clear")["actions"][0]["kind"], "ron")
        self.assertFalse(self.expected("actions.temporary")["actions"])
        self.assertEqual(self.expected("verify.accepted")["action_id"], "a")
        for case in ("illegal", "stale", "missing_fact"):
            self.assertIsNone(self.expected("verify."+case))

    def test_east_four(self):
        for fmt, phase, action in [("east_only", "last", "end"), ("hanchan", "regular", "advance"),
                                   ("unknown", "unknown", "unknown")]:
            result = self.expected("rules.east_four_"+fmt)
            self.assertEqual((result["phase"], result["transition"]["action"]), (phase, action))
        next_hand = self.expected("rules.east_four_hanchan")["transition"]["next_hand"]
        self.assertEqual((next_hand["round_wind"], next_hand["round_number"]), ("S", 1))

    def test_scores(self):
        for fmt in FORMATS:
            ron = self.expected("score.ron_red_"+fmt)
            self.assertEqual((ron["red"], ron["deltas"]), (1, [0, 4500, 0, -4500]))
            tsumo = self.expected("score.tsumo_"+fmt)
            self.assertEqual(sum(tsumo["deltas"]), 0)
            self.assertEqual(sum(v < 0 for v in tsumo["deltas"]), 3)
            self.assertIsNone(self.expected("score.no_yaku_"+fmt))

    def test_dual_sources(self):
        for fmt in FORMATS:
            case = self.index["sources.pon_"+fmt]
            pair = case["expected"]
            self.assertEqual(pair["AkagiLog"], pair["SteamVision"])
            state = pair["AkagiLog"]["state"]
            self.assertEqual(state["match_format"], fmt)
            self.assertIn("0m", state["hand"])
            self.assertEqual(state["melds"][1][0]["kind"], "pon")
            self.assertEqual(state["scores"], [28000, 23000, 27000, 22000])
            self.assertTrue(pair["SteamVision"]["actions"])
            broken = deepcopy(case["input"])
            broken["SteamVision"]["state"]["hand"][3] = "5m"
            with self.assertRaisesRegex(ValueError, "source_mismatch"):
                evaluate("sources", broken)

    def test_repeated_draw(self):
        for fmt in FORMATS:
            steps = self.expected("match.repeated_"+fmt)
            self.assertEqual([s["reference"]["decision_id"] for s in steps if s["reference"]],
                             ["synthetic/1/2", "synthetic/1/10"])
            self.assertIsNone(steps[-2]["reference"])
            self.assertEqual(steps[-1]["reference"]["decision_id"], steps[-1]["decision_id"])
            self.assertFalse(any(s["reference"] for s in self.expected("match.unresolved_"+fmt)))
            states = self.expected("state."+fmt)
            self.assertEqual(states[2]["state"]["draw"], "0p")
            self.assertEqual(states[-1]["state"]["draw"], "0p")
            self.assertEqual(states[-1]["state"]["remaining"], 65)
            self.assertIsNone(states[4]["event"]["payload"]["tile"])

    def test_early_and_invalid_references(self):
        early = self.expected("match.early")
        self.assertTrue(early[-2]["reference"])
        self.assertIsNone(early[-1]["reference"])
        for name in ("expired", "illegal"):
            self.assertFalse(any(s["reference"] for s in self.expected("match."+name)))

    def test_sync(self):
        self.assertEqual([s["error"] for s in self.expected("state.wrong_actor")[-2:]],
                         ["web_state_invalid", "desynchronized"])
        for name, reasons in [("expired", ["expired"]), ("gap", ["gap", "unsynced"]),
                              ("history_duplicate", ["history", "duplicate"]),
                              ("rotation_replay", ["source_reset", "boundary", "boundary", "replay"])]:
            steps = self.expected("guard."+name)[-len(reasons):]
            self.assertEqual([s["reason"] for s in steps], reasons)
            self.assertFalse(any(s["allow"] for s in steps))

    def test_mock_decisions(self):
        for fmt in FORMATS:
            for name, count, source, reason in [
                ("missing", 0, "none", "missing_reference"), ("expired", 0, "none", "timeout"),
                ("cancel", 1, "none", "cancelled"), ("timeout", 1, "fallback", "timeout"),
                ("normal", 1, "cloud", None),
            ]:
                out = self.expected("decision."+name+"_"+fmt)
                result = out["result"]
                self.assertEqual((out["request_count"], result["source"], result["fallback_reason"]),
                                 (count, source, reason))
                self.assertEqual(out["delivered"], [] if source == "none" else [result])
                if source == "fallback":
                    self.assertEqual(result["action"], result["reference"])
