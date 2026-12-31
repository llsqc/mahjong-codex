"""Only local synthetic clips. Negative controls mutate fresh copies in memory."""
import json
import unittest
from collections import Counter

from situations118 import ROOT, library, replay


def unique(pairs):
    obj = dict(pairs)
    if len(obj) != len(pairs):
        raise ValueError("duplicate key")
    return obj


def read(name):
    return json.loads((ROOT/name).read_text(encoding="utf-8"), object_pairs_hook=unique)


class Situations(unittest.TestCase):
    def test_rule_probes_and_reproducible_files(self):
        generated = dict(library())
        self.assertEqual(set(generated), {p.name for p in ROOT.glob("*.json")})
        for name, obj in generated.items():
            with self.subTest(name=name):
                self.assertEqual(read(name), obj)
                self.assertEqual((ROOT/name).read_bytes().replace(b"\r\n", b"\n"),
                                 (json.dumps(obj, ensure_ascii=False, indent=2)+"\n").encode())

    def test_index_and_prefixes(self):
        index = read("index.json")
        self.assertIs(index["partial"], True)
        rows = index["clips"]
        self.assertEqual(Counter(r["format"] for r in rows), {"east_only": 9, "hanchan": 9})
        self.assertEqual(len({r["clip_id"] for r in rows}), 18)
        for row in rows:
            item = read(row["file"])
            with self.subTest(clip=item["clip_id"]):
                self.assertIs(item["partial"], True)
                self.assertNotIn("match_id", item)
                self.assertNotIn("final_scores", item)
                for key in ("clip_id", "title", "format"):
                    self.assertEqual(row[key], item[key])
                events = item["events"]
                self.assertEqual(events[0], dict(type="start_game", id=0))
                self.assertEqual(events[1]["type"], "start_kyoku")
                self.assertEqual(sum(events[1]["scores"]), 100000)
                self.assertEqual(events[1]["tehais"][1:], [["?"]*13]*3)
                for event in events:
                    self.assertNotIn(event["type"], ("end_game", "end_kyoku", "pass"))
                    if event["type"] == "tsumo":
                        self.assertEqual(event["actor"] != 0, event["pai"] == "?")
                triggers = [p["seq"] for p in item["checkpoints"]]
                self.assertEqual(row["triggers"], triggers)
                self.assertEqual(triggers, sorted(set(triggers)))
                self.assertEqual(triggers[-1], len(events))
                for seq in triggers:
                    self.assertGreater(seq, 2)
                    replay(item["clip_id"], item["format"], events[:seq])

    def test_pass_across_draw(self):
        for prefix in ("east", "south"):
            points = read(prefix+"-pass.json")["checkpoints"]
            self.assertEqual([p["expected"] for p in points[-3:]],
                             [["ron", "pass"], [], [] if prefix == "south" else ["ron", "pass"]])

    def test_seat_and_wrong_wait(self):
        for prefix in ("east", "south"):
            self.assertEqual(read(prefix+"-seat.json")["checkpoints"][0]["expected"], [])
            self.assertIn("chi", read(prefix+"-chi.json")["checkpoints"][0]["expected"])
            points = read(prefix+"-pairs.json")["checkpoints"]
            self.assertEqual([p["expected"] for p in points], [[], ["ron", "pass"]])

    def reject(self, name, mutate):
        clip = read(name+".json")
        events = clip["events"]
        mutate(events)
        with self.assertRaisesRegex(ValueError, "web_state_invalid"):
            replay(name, clip["format"], events)

    def test_missing_draw(self):
        self.reject("east-pon", lambda events: events.pop(2))

    def test_wrong_call_source(self):
        self.reject("south-chi", lambda events: events[-1].update(target=2))

    def test_unheld_consumed_tile(self):
        self.reject("east-pon", lambda events: events[-1].update(consumed=["C", "C"]))

    def test_wrong_acceptance(self):
        self.reject("south-pressure", lambda events: events[5].update(actor=2))

    def test_non_dealer_opening_draw(self):
        self.reject("east-kan", lambda events: events[2].update(actor=1))

    def test_illegal_dora(self):
        self.reject("south-kan", lambda events: events.pop(3))
