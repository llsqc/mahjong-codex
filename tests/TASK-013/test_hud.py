from dataclasses import replace
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

import cv2
import numpy as np

from src.capture import Frame
from src.vision.hud import Hud, Templates, REGIONS
from src.vision.hud.verify import verify
from src.vision.regions import SteamRegions, Anchor


def render(text, width=260):
    image = np.zeros((40, width, 3), np.uint8)
    cv2.putText(image, text, (5, 30), cv2.FONT_HERSHEY_SIMPLEX, .86,
                (255, 255, 255), 2, cv2.LINE_8)
    return image


def templates():
    return Templates(digits={k: render(k) for k in "0123456789-"},
                     rounds={(w, i): render(w + str(i)) for w in "ESWN" for i in range(1, 5)},
                     formats={"east_only": render("EAST"), "hanchan": render("HALF")},
                     buttons={k: render(k) for k in ("chi", "pon", "ron", "pass")},
                     idle=render(""))


LAYOUT = {key: (0, 40*i, 260, 40) for i, key in enumerate(REGIONS)}
RECT = (0, 0, 260, 40*len(REGIONS))


def table(center="E2   HALF", buttons="pon   pass", timer="8"):
    return np.vstack([render(x) for x in
                      (center, "25000", "14700", "-3600", "63900", buttons, timer)])


class HudTest(unittest.TestCase):
    def setUp(self):
        self.hud = Hud(templates())
        self.tracker = SteamRegions(RECT[2:], LAYOUT, lambda _: Anchor(RECT, .96), full_interval=5)
        self.seq = 0

    def step(self, ms, batch="steam-001", **kwargs):
        self.seq += 1
        frame = Frame(self.seq, ms, RECT, 144, table(**kwargs), True)
        self.scan = self.tracker.scan(frame)
        self.obs = self.hud.observe(self.scan, ms, batch)
        return {k: o.value for k, o in self.obs.items()}

    def stable(self, ms=0, **kwargs):
        self.step(ms, **kwargs)
        return self.step(ms + 20, **kwargs)

    def test_fields_refresh_and_contract(self):
        self.assertTrue(all(x is None for x in self.step(0).values()))
        for t in range(1, 8):
            got = self.step(t)
            self.assertEqual(got, dict(round_wind="E", round_number=2, match_format="hanchan",
                                       score_0=25000, score_1=14700, score_2=-3600, score_3=63900,
                                       buttons=("pon", "pass"), timer=8))
            for key, obs in self.obs.items():
                self.assertEqual((obs.region, obs.frame_seq, obs.calibration_id),
                                 (key, self.seq, "steam-001"))
                self.assertTrue(.88 <= obs.confidence <= .96)

    def test_independent_format_and_round(self):
        got = self.stable(center="E1   ???")
        self.assertIsNone(got["match_format"])
        self.assertEqual(got["round_number"], 1)
        got = self.stable(100, center="S4   EAST")
        self.assertEqual(got["match_format"], "east_only")
        self.assertEqual(got["round_wind"], "S")
        self.assertIsNone(self.stable(200, center="???")["round_wind"])

    def test_numbers(self):
        bank = self.hud.templates
        for i in range(100):
            self.assertEqual(bank.number(render(str(i)), True)[0], i)
        for bad in ("", "?", "1+2", "-1", "123"):
            self.assertIsNone(bank.number(render(bad), True)[0])

    def test_score_orientation(self):
        bank = Templates(digits={k: render(k) for k in "0123456789-"},
                         score_turns={f"score_{i}": i for i in range(4)})
        for seat in range(4):
            key = f"score_{seat}"
            image = np.rot90(render("-3600"), -seat)
            self.assertEqual(bank.read(key, image)[key][0], -3600)
        for invalid in ({"timer": 1}, {"score_4": 1}, {"score_0": True}, {"score_0": 4}):
            with self.assertRaises(ValueError):
                Templates(score_turns=invalid)

    def test_partial_and_ambiguous_buttons(self):
        self.assertIsNone(self.stable(buttons="pon   ???")["buttons"])
        self.assertIsNone(self.stable(100, buttons="pon   pon")["buttons"])
        bank = Templates(buttons={"ron": render("x"), "pon": render("x")})
        self.assertIsNone(bank.actions(render("x"))[0])

    def test_disappear_and_reopen(self):
        self.stable()
        pending = self.step(50, buttons="")
        self.assertIsNone(pending["buttons"])
        self.assertIsNone(pending["timer"])
        self.assertEqual(self.step(70, buttons="")["buttons"], ())
        self.assertEqual(self.stable(100, timer="10")["timer"], 10)

    def test_clock_jitter_and_stall(self):
        self.stable()
        self.assertIsNone(self.step(50, timer="2")["timer"])
        self.assertIsNone(self.step(70, timer="2")["timer"])
        self.assertIsNone(self.stable(100, timer="9")["timer"])
        self.assertEqual(self.stable(900, timer="7")["timer"], 7)
        self.assertIsNone(self.step(2500, timer="7")["timer"])
        self.assertIsNone(self.stable(2600, timer="")["timer"])
        self.assertEqual(self.stable(2700, timer="5")["timer"], 5)

    def test_deadline_opt_in_age_and_non_extension(self):
        self.stable()
        self.assertIsNone(self.hud.deadline_ms(20))
        self.hud = Hud(templates(), live_clock=True)
        self.step(30)
        self.assertIsNone(self.hud.deadline_ms(29))
        self.assertEqual(self.hud.deadline_ms(1029), 8030)
        self.assertIsNone(self.hud.deadline_ms(1030))
        self.step(1040)
        self.assertIsNone(self.hud.deadline_ms(1040))
        self.assertEqual(self.stable(1100, timer="7")["timer"], 7)
        self.assertEqual(self.hud.deadline_ms(1120), 8030)
        self.step(1200, buttons="")
        self.assertIsNone(self.hud.deadline_ms(1200))

    def test_low_timer_match_and_static_timer_diagnostic(self):
        bank = templates()
        bank.number = lambda image, timer: (8, .899) if timer else (25000, 1.)
        self.hud = Hud(bank, live_clock=True)
        self.assertIsNone(self.stable()["timer"])
        self.assertIsNone(self.hud.deadline_ms(20))
        self.assertEqual(self.obs["score_0"].value, 25000)

    def test_expired_zero_and_missing_timer(self):
        self.hud = Hud(templates(), live_clock=True)
        self.stable(timer="1")
        self.step(900, timer="1")
        self.assertEqual(self.hud.deadline_ms(1019), 1020)
        self.assertIsNone(self.hud.deadline_ms(1020))
        self.step(1050, timer="1")
        self.assertIsNone(self.hud.deadline_ms(1050))
        self.stable(1100, timer="0")
        self.assertIsNone(self.hud.deadline_ms(1120))
        self.hud.reset()
        self.stable(1300)
        self.step(1400, timer="")
        self.assertIsNone(self.hud.deadline_ms(1400))

    def test_low_confidence_missing_buttons_and_invalid_order(self):
        self.hud = Hud(templates(), live_clock=True)
        self.stable()
        self.assertIsNotNone(self.hud.deadline_ms(20))
        self.assertEqual(self.hud.observe(self.scan, 25, "steam-001"), {})
        self.assertIsNone(self.hud.deadline_ms(25))
        for scan in (replace(self.scan, confidence=.899),
                     replace(self.scan, pending=("buttons",)),
                     replace(self.scan, regions={"timer": self.scan.regions["timer"]})):
            self.hud.reset()
            obs = self.hud.observe(scan, 30)
            self.assertIsNone(obs["timer"].value)
            self.assertIsNone(self.hud.deadline_ms(30))
        self.hud.reset()
        self.hud.observe(replace(self.scan, confidence=.90), 40)
        self.assertEqual(self.hud.deadline_ms(40), 8040)

    def test_repeated_fast_drops(self):
        self.stable()
        self.assertEqual(self.stable(100, timer="7")["timer"], 7)
        self.assertIsNone(self.stable(200, timer="6")["timer"])
        self.assertEqual(self.stable(1400, timer="6")["timer"], 6)

    def test_missing_templates_and_scaled_digits(self):
        self.hud = Hud(Templates())
        self.assertTrue(all(x is None for x in self.stable().values()))
        image = cv2.resize(render("25000"), None, fx=2, fy=2, interpolation=cv2.INTER_NEAREST)
        self.assertEqual(templates().number(image, False)[0], 25000)

    def test_version_order_and_capture_loss(self):
        self.stable()
        self.assertEqual(self.hud.observe(self.scan, 30, "steam-001"), {})
        self.assertEqual(self.stable(80, timer="12", batch="steam-002")["timer"], 12)
        bad = self.tracker.scan(Frame(5, 200, RECT, 144, None, False))
        self.assertEqual(self.hud.observe(bad, 200), {})
        self.seq = 5
        self.assertIsNone(self.step(300)["timer"])
        self.assertEqual(self.step(320)["timer"], 8)


class ReplayTest(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.batch = self.root / "steam-001"
        self.batch.mkdir()
        (self.batch / "frame-001.png").write_bytes(cv2.imencode(".png", table())[1].tobytes())
        self.meta = dict(schema=1, source="steam", calibration_id="steam-001",
                         base=RECT[2:], dpi=144, regions=LAYOUT, frames=["steam-001/frame-001.png"])

    def replay(self):
        for path in (self.root / "current.json", self.batch / "manifest.json"):
            path.write_text(json.dumps(self.meta), encoding="utf8")
        return verify(self.root, templates())

    def test_synthetic_package(self):
        result = self.replay()
        self.assertEqual(result["regions"], sorted(REGIONS))
        self.assertEqual(result["non_null"]["timer"], 1)
        self.assertIsNone(result["deadline_ms"])
        self.assertEqual(result["dynamic_clock"], "untested")
        self.meta["regions"] = {"timer": LAYOUT["timer"]}
        self.assertEqual(self.replay()["non_null"]["buttons"], 0)

    def test_unsafe_paths(self):
        for path in ("steam-002/frame.png", "steam-001/../x.png", "C:/x.png", "/x.png"):
            self.meta["frames"] = [path]
            with self.assertRaises(ValueError):
                self.replay()

    def test_static_without_dynamic_regions(self):
        self.meta["regions"] = {k: v for k, v in LAYOUT.items() if k not in ("buttons", "timer")}
        self.replay()
        labels = {self.meta["frames"][0]: dict(match_format="hanchan", round_number=2,
                                              round_wind="E", score_0=25000, score_1=1)}
        result = verify(self.root, templates(), "steam-001", labels=labels)
        fields = result["static_fields"]
        for key in ("match_format", "round_wind", "round_number", "score_0"):
            self.assertEqual(fields[key]["status"], "pass")
        self.assertEqual(fields["score_1"]["wrong"], 1)
        self.assertEqual(fields["score_1"]["status"], "fail")
        self.assertEqual(fields["score_2"]["status"], "untested")
        self.assertEqual(result["dynamic_clock"], "untested")
        self.assertIsNone(result["deadline_ms"])

    def test_static_unknown_and_low_confidence(self):
        self.meta["regions"] = {"score_0": LAYOUT["score_0"]}
        self.replay()
        labels = {self.meta["frames"][0]: dict(round_number=2, score_0=25000)}
        bank = templates()
        bank.number = lambda image, timer: (25000, .89)
        fields = verify(self.root, bank, "steam-001", labels=labels)["static_fields"]
        self.assertEqual(fields["score_0"]["low_confidence"], 1)
        self.assertEqual(fields["round_number"]["unknown"], 1)
        self.assertEqual(fields["round_number"]["total"], 1)
        for row in (dict(timer=8), dict(score_0=True), dict(round_number=5), {}):
            with self.assertRaises(ValueError):
                verify(self.root, bank, "steam-001", labels={self.meta["frames"][0]: row})
        with self.assertRaises(ValueError):
            verify(self.root, bank, labels=labels)

    def test_no_hud(self):
        self.meta["regions"] = {"hand": [0, 0, 80, 20]}
        result = self.replay()
        self.assertEqual(result["missing"], sorted(REGIONS))
        self.assertFalse(any(result["non_null"].values()))

    def test_batch_pin_and_copy(self):
        self.replay()
        with self.assertRaisesRegex(ValueError, "unexpected batch"):
            verify(self.root, templates(), "steam-002")
        (self.batch / "manifest.json").write_text(json.dumps(dict(self.meta, dpi=96)))
        with self.assertRaisesRegex(ValueError, "manifest mismatch"):
            verify(self.root, templates(), "steam-001")

    def test_black_low_and_changed(self):
        second = table(buttons="")
        second[:40] = 70
        (self.batch / "second.png").write_bytes(cv2.imencode(".png", second)[1].tobytes())
        self.meta["frames"].append("steam-001/second.png")
        result = self.replay()
        stats = result["diagnostics"]
        self.assertEqual(stats["buttons"]["black"], 1)
        self.assertEqual(stats["buttons"]["changes"], 1)
        self.assertEqual(stats["score_1"]["changes"], 0)
        self.assertEqual(stats["center"]["low_contrast"], 1)
        self.assertEqual(result["non_null"]["buttons"], 1)
        self.assertEqual(result["non_null"]["timer"], 1)

    def test_malformed(self):
        for bad in (dict(regions={"score_2": [0, 0, True, 5]}),
                    dict(regions={"hand": [-1, 0, 2, 5]}), dict(schema=True),
                    dict(frames=[None]), dict(frames=None), dict(base=[100])):
            original = self.meta
            self.meta = dict(original, **bad)
            with self.assertRaises(ValueError):
                self.replay()
            self.meta = original

    def test_duplicate_keys_and_corrupt_png(self):
        self.replay()
        current = self.root / "current.json"
        current.write_text('{"schema":1,' + json.dumps(self.meta)[1:], encoding="utf8")
        with self.assertRaisesRegex(ValueError, "duplicate key"):
            verify(self.root, templates())
        (self.batch / "frame-001.png").write_bytes(b"not a png")
        with self.assertRaisesRegex(ValueError, "png"):
            self.replay()

    def test_geometry(self):
        self.meta["base"] = [261, 280]
        with self.assertRaises(ValueError):
            self.replay()
