"""Only deterministic in-memory MJAI. No other batch-20 artifact required."""
from copy import deepcopy
from importlib.util import module_from_spec, spec_from_file_location
import json
from pathlib import Path
import unittest

from src.replay.simulation import scenario

spec = spec_from_file_location("reviewnotes120", Path(__file__).with_name("notes.py"))
notes = module_from_spec(spec)
spec.loader.exec_module(notes)
annotate = notes.annotate


def sample(fmt="east_only"):
    events = list(scenario(fmt))
    events[0]["id"] = 0
    scores = [25000] * 4
    for event in events:
        if "deltas" in event:
            scores = [a + b for a, b in zip(scores, event["deltas"])]
    return dict(schema_version=1, synthetic=True, match_id="demo-01", format=fmt,
                title="合成演示", theme="ordinary", events=events,
                final_scores=scores, annotations=[])


def decisions(record):
    return [n for n in annotate(record) if n["kind"] == "decision"]


def fragment(hand, *moves, dealer=0):
    record = sample()
    start, opening = record["events"][:2]
    opening.update(oya=dealer, kyoku=dealer + 1)
    opening["tehais"][0] = hand.split()
    record["events"] = [start, opening, *moves]
    return record


def draw(tile):
    return dict(type="tsumo", actor=0, pai=tile)


def discard(tile, drawn=True):
    return dict(type="dahai", actor=0, pai=tile, tsumogiri=drawn)


class ReviewNotes(unittest.TestCase):
    def test_recovery_marker_is_review_only(self):
        r = fragment("1m 2m 3m 4m 5m 6m 2p 3p 4p 6s 7s 8s E", draw("E"),
                     dict(type="hora", actor=0, target=0, pai="E"),
                     dict(type="end_kyoku"), dict(type="end_game"))
        original = annotate(r)
        r["theme"] = "special"
        marked = annotate(r)
        self.assertEqual(marked[:-1], original)
        self.assertEqual((marked[-1]["seq"], marked[-1]["kind"]), (3, "fault"))
        r["events"].pop()
        self.assertEqual(annotate(r), original)

    def test_044_both_calendars(self):
        for fmt, hands in (("east_only", 5), ("hanchan", 9)):
            r = sample(fmt)
            before = deepcopy(r)
            output = annotate(r)
            self.assertEqual(r, before)
            self.assertEqual(output, json.loads(json.dumps(output)))
            self.assertEqual(len(output), hands * 4)
            self.assertEqual(len({n["seq"] for n in output}), len(output))
            turns = [n for n in output if n["kind"] == "decision"]
            self.assertEqual([n["seq"] for n in turns], [
                i for i, e in enumerate(r["events"], 1)
                if e["type"] == "tsumo" and e["actor"] == 0])
            self.assertEqual([n["actual"] for n in turns], ["手切东", "摸切六筒", "摸切二索"] * hands)
            self.assertEqual((turns[0]["akagi"], turns[0]["codex"]), ("摸切四万", "手切东"))
            self.assertIn("分歧", turns[0]["text"])
            for n in output:
                self.assertLessEqual(set(n), {"seq", "kind", "text", "akagi", "codex", "actual"})
                self.assertIn("模拟", n["text"])
                if n["kind"] == "highlight":
                    self.assertEqual(r["events"][n["seq"] - 1]["type"], "start_kyoku")
                else:
                    self.assertTrue(n["akagi"] and n["codex"])
                    self.assertIn("备选", n["text"])

    def test_batch_isolation_20_variants(self):
        keys = set()
        for i in range(20):
            r = sample("hanchan" if i % 2 else "east_only")
            r["match_id"] = f"sample-{i+1:02}"
            # Vary the first hand's visible draws, never the settlement.
            r["events"][2]["pai"] = ("2m", "3s", "4m", "5mr", "7p")[i % 5]
            r["events"][1]["tehais"][0][0] = ("1m", "2p", "3p", "4s")[i // 5]
            turns = decisions(r)
            self.assertEqual(len(turns), 27 if i % 2 else 15)
            self.assertEqual(turns[0]["actual"], "手切东")
            self.assertTrue(all(t["akagi"] and t["codex"] and t["actual"] for t in turns))
            keys.update((r["match_id"], t["seq"]) for t in turns)
        self.assertEqual(len(keys), 420)

    def test_prefix_and_actual_are_separate(self):
        r = sample()
        baseline = decisions(r)[0]
        r["events"] = r["events"][:3]
        self.assertEqual(decisions(r), [dict(baseline, actual=None)])
        r["events"].append(discard("4m"))
        self.assertEqual(decisions(r), [dict(baseline, actual="摸切四万")])
        r["events"][3] = discard("9s", False)  # absent from hand
        self.assertEqual(decisions(r), [dict(baseline, actual=None)])

    def test_hidden_and_metadata_cannot_steer(self):
        r = sample()
        expected = annotate(r)
        r.update(title="private", theme="disagreement", final_scores=[0]*4,
                 annotations=[dict(seq=3, text="private", codex="private")])
        for e in r["events"]:
            if e["type"] == "start_kyoku":
                e["tehais"][1:] = [["private"] * 13 for _ in range(3)]
            if e["type"] == "tsumo" and e["actor"]:
                e["pai"] = "private"
        self.assertEqual(annotate(r), expected)

    def test_wrong_turn_stops_before_same_tile(self):
        r = sample()
        r["events"].insert(3, dict(discard("4m"), actor=1))
        result = annotate(r)
        self.assertEqual(result[-1]["kind"], "fault")
        self.assertEqual(result[-1]["seq"], 4)
        self.assertIsNone(result[-2]["actual"])
        self.assertEqual(len(decisions(sample())), 15)

    def test_red_and_normal_five_stay_distinct(self):
        r = fragment("1m 3m 5m 9m 2p 4p 7p 1s 5s 8s E P C", draw("5mr"), discard("5m", False))
        turn, = decisions(r)
        self.assertEqual(turn["akagi"], "摸切赤五万")
        self.assertEqual(turn["actual"], "手切五万")

    def test_calls_use_own_trigger(self):
        for kind, consumed in (("chi", ["2m", "3m"]), ("pon", ["1m", "1m"])):
            r = fragment(" ".join(consumed) + " 6m 9m 2p 4p 7p 1s 5s 8s E P C",
                         dict(draw("?"), actor=3), dict(discard("1m"), actor=3),
                         dict(type=kind, actor=0, target=3, pai="1m", consumed=consumed),
                         discard("P", False), dealer=3)
            turn, = decisions(r)
            self.assertEqual(turn["seq"], 5)
            self.assertEqual(turn["actual"], "手切白")
            self.assertTrue(turn["codex"].startswith("手切"))

    def test_unknown_evidence_and_reach_binding(self):
        r = fragment("1m 2m 3m 4m 5m 6m 2p 3p 4p 6s 7s 8s E",
                     draw("C"), dict(type="reach", actor=0), discard("C"))
        turn, = decisions(r)
        self.assertIsNone(turn["akagi"])
        self.assertIsNone(turn["codex"])
        self.assertIn("unknown", turn["text"])
        self.assertEqual(turn["actual"], "立直摸切中")
        r["events"].pop()
        self.assertIsNone(decisions(r)[0]["actual"])

    def test_kan_and_replacement_are_separate(self):
        r = fragment("1m 1m 1m 9m 2p 4p 7p 1s 5s 8s E P C",
                     draw("1m"), dict(type="ankan", actor=0, consumed=["1m"] * 4),
                     dict(type="dora", dora_marker="3p"), draw("5pr"), discard("5pr"))
        kan, replacement = decisions(r)
        self.assertEqual(kan["seq"], 3)
        self.assertIsNone(kan["codex"])
        self.assertEqual(kan["actual"], "暗杠一万、一万、一万、一万")
        self.assertEqual(replacement["seq"], 6)
        self.assertEqual(replacement["actual"], "摸切赤五筒")
        self.assertEqual(replacement["akagi"], "摸切赤五筒")

    def test_win_is_review_only(self):
        r = fragment("1m 2m 3m 4m 5m 6m 2p 3p 4p 6s 7s 8s E", draw("E"),
                     dict(type="hora", actor=0, target=0, pai="E"))
        win, = decisions(r)
        self.assertIsNone(win["codex"])
        self.assertEqual(win["actual"], "自摸和了")
        r["events"].pop()
        self.assertEqual(decisions(r), [dict(win, actual=None)])

    def test_missing_own_draw_does_not_borrow_next(self):
        r = sample()
        r["events"][2]["pai"] = "?"
        turn, = decisions(r)
        self.assertEqual(turn["seq"], 3)
        self.assertIn("unknown", turn["text"])
        self.assertTrue(all(turn[k] is None for k in ("akagi", "codex", "actual")))

    def test_reject_non_demo_and_wrong_seat(self):
        for change in (dict(synthetic=1), dict(schema_version=True), dict(format="unknown"),
                       dict(match_id="bad/id"), dict(events=[dict(type="start_game", id=1)])):
            with self.assertRaises(ValueError):
                annotate(dict(sample(), **change))


if __name__ == "__main__":
    unittest.main()
