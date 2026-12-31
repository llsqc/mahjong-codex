import json
from pathlib import Path
import tempfile
import unittest

import cv2
import numpy as np

from src.capture import Frame
from src.domain import State
from src.vision.regions import Anchor, SteamRegions
from src.vision.table import Faces, TableReader, called_discard, read_region
from src.vision.table.probe import inspect_pack

BG = (18, 85, 32)
W, H = 20, 30


def glyph(n):
    image = np.full((H, W, 3), 240, np.uint8)
    image[2:6, 3:17] = (40, 30, 190)
    for bit in range(6):
        y, x = 8 + bit // 2 * 7, 3 + bit % 2 * 8
        if n & (1 << bit):
            image[y:y+6, x:x+6] = (40, 30, 20)
    return image


codes = [f"{i}{s}" for s in "mps" for i in range(10)] + [f"{i}z" for i in range(1, 8)]
tiles = {t: glyph(i) for i, t in enumerate(codes + ["back"])}
model = Faces(tiles, BG)


def render(rows, seat=0):
    image = np.full((132, 320, 3), BG, np.uint8)
    for row, line in enumerate(rows):
        x, y = 4, 55 + row * 35
        for item in line.split():
            if item == "|":
                x += 12
                continue
            for level, code in enumerate(item.split("+")):
                face = tiles[code.lstrip("<>")]
                if code.startswith((">", "<")):
                    face = np.rot90(face, 1 if code[0] == ">" else -1)
                h, w = face.shape[:2]
                bottom = y - level * (W + 2)
                image[bottom-h:bottom, x:x+w] = face
            x += w + 2
    return np.rot90(image, seat).copy()


class TableTests(unittest.TestCase):
    def test_seats_wrap_and_last_row_overflow(self):
        for seat in range(4):
            rows = ["1m 2m <0p 4m 5m 6m", "7m 8m 9m 1p 2p 3p", "4p 5p 6p 7p 8p 9p 1z"]
            result, score = read_region(f"river_{seat}", render(rows, seat), model)
            self.assertEqual(result["riichi_index"], 2)
            self.assertEqual([d["tile"] for d in result["discards"]],
                             " ".join(rows).replace("<", "").split())
            self.assertEqual(score, 1.)

    def test_noisy_faces(self):
        rng = np.random.default_rng(12)
        for seat in range(4):
            for code in codes:
                image = render([">" + code], seat)
                noise = rng.integers(-6, 7, size=image.shape, dtype=np.int16)
                sample = np.clip(image + noise, 0, 255).astype(np.uint8)
                result, _ = read_region(f"river_{seat}", sample, model)
                self.assertEqual(result, dict(discards=[dict(tile=code)], riichi_index=0))

    def test_meld_sources(self):
        for seat in range(4):
            for index in range(3):
                line = ["5p"] * 3
                line[index] = ">0p"
                moves, _ = read_region(f"meld_{seat}", render([" ".join(line)], seat), model)
                self.assertEqual(moves, [dict(kind="pon", tile="0p", consumed=["5p"]*2,
                                              target=(seat + [-1, 2, 1][index]) % 4)])

    def test_groups(self):
        image = render([">3s 4s 0s | 1z 1z 1z <1z | back 7z 7z back"])
        moves, _ = read_region("meld_0", image, model)
        self.assertEqual([m["kind"] for m in moves], ["chi", "daiminkan", "ankan"])
        self.assertEqual(moves[0]["consumed"], ["4s", "0s"])
        self.assertEqual(moves[2]["consumed"], ["7z"] * 4)

    def test_reject(self):
        for region, rows in [("meld_0", ["1m >2m 3m"]), ("meld_0", ["back 5s 5s back"]),
                             ("river_0", [">1p >2p"]), ("river_0", ["1p", "2p"]),
                             ("dora", []), ("dora", ["back back"])]:
            with self.assertRaises(ValueError):
                read_region(region, render(rows), model)
        dup = Faces({"1m": tiles["1m"], "2m": tiles["1m"]}, BG)
        with self.assertRaises(ValueError):
            read_region("dora", render(["1m"]), dup)

    def test_missing_middle_and_clipped_tile(self):
        image = render(["1p 2p 3p"])
        image[:, 26:46] = BG
        for crop in (image, render(["1p 2p 3p"])[:, :60]):
            with self.assertRaises(ValueError):
                read_region("river_0", crop, model)

    def test_dora(self):
        value, _ = read_region("dora", render(["0s 5s 7z back back"]), model)
        self.assertEqual(value, ["0s", "5s", "7z"])

    def setUp(self):
        self.seq = 0
        self.reader = TableReader({"river_0": model, "meld_1": model})
        self.tracker = SteamRegions((452, 320), {"river_0": (0, 0, 320, 132),
                                                "meld_1": (320, 0, 132, 320)},
                                    lambda _: Anchor((0, 0, 452, 320), .96))

    def step(self, line="", meld="", cover=False, dpi=96):
        image = np.zeros((320, 452, 3), np.uint8)
        image[:132, :320] = render([line])
        image[:, 320:] = render([meld], 1)
        if cover:
            image[31:42, 7:19] = 0
        self.seq += 1
        frame = Frame(self.seq, self.seq, (20, 50, 452, 320), dpi, image, True)
        return self.reader.read(self.tracker.scan(frame))

    def stable(self, *args, **kwargs):
        self.step(*args, **kwargs)
        return self.step(*args, **kwargs)

    def test_called_and_upgrade(self):
        before = self.stable("2z >0p")
        after = self.stable("2z", ">0p 5p 5p")
        patch = called_discard(before, after, 1)
        self.assertEqual(patch, dict(source=0, visible_index=1, discard=dict(tile="0p", called_by=1)))
        self.assertIsNone(called_discard(after, after, 1))
        self.assertIsNone(called_discard(self.stable("2z 5p"), self.stable("2z", ">0p 5p 5p"), 1))
        added = self.stable("2z", ">0p+<5p 5p 5p")
        self.assertIsNone(called_discard(after, added, 1))
        groups = added["meld_1"].to_dict()["value"]
        self.assertEqual(groups, [dict(kind="kakan", consumed=["0p", "5p", "5p"],
                                       target=0, tile="5p")])
        # Strict v1 accounting would reject a fifth five or a missing source.
        State(dict(match_format="unknown", round_wind=None, round_number=None, honba=None,
                   sticks=None, dealer=None, draw=None, self=0, hand=[None]*13, scores=[None]*4,
                   discards=[["2z", patch["discard"]], [], [], []], melds=[[], groups, [], []],
                   dora_indicators=[], history_complete=True))

    def test_same_tile_stays_visible_and_repeated_chi(self):
        before = self.stable("3s 3s", ">3s 4s 5s")
        after = self.stable("3s", ">3s 4s 5s | >3s 4s 5s")
        self.assertEqual(called_discard(before, after, 1)["visible_index"], 1)
        self.assertEqual(len(after["river_0"].value["discards"]), 1)
        self.assertEqual(len(after["meld_1"].value), 2)
        self.assertIsNone(called_discard(before, self.stable("3s", ">3s 4s 5s | >3s 4s 5s",
                                                            dpi=144), 1))

    def test_missing_meld_cannot_link_a_disappearing_tile(self):
        before = self.stable("1p")
        self.reader.models.pop("meld_1")
        after = self.stable("", ">1p 1p 1p")
        self.assertIsNone(after["meld_1"].value)
        self.assertEqual(after["meld_1"].confidence, 0.)
        self.assertEqual(after["river_0"].value["discards"], ())
        self.assertIsNone(called_discard(before, after, 1))

    def test_empty_requires_matching_unmasked_background(self):
        for image in (render([]) + 1, render([])[:4]):
            with self.assertRaises(ValueError):
                read_region("meld_0", image, model)
        image = render([])
        image[:8, :8] = 0
        with self.assertRaises(ValueError):
            read_region("river_0", image, Faces(tiles, image))

    def test_pending_occlusion_loss_and_geometry(self):
        first = self.stable("1m")
        self.assertEqual(first["river_0"].confidence, .96)
        self.assertIsNone(first["dora"].value)
        self.assertIsNone(self.step("1m", cover=True)["river_0"].value)
        self.assertIsNone(self.step("1m", cover=True)["river_0"].value)
        self.assertIsNone(self.step("1m")["river_0"].value)
        self.assertEqual(self.step("1m")["river_0"].value, first["river_0"].value)
        self.assertIsNone(self.step("1m", dpi=144)["river_0"].value)
        self.assertNotEqual(self.step("1m", dpi=144)["river_0"].calibration_id,
                            first["river_0"].calibration_id)
        invalid = Frame(10, 10, (0, 0, 0, 0), 0, None, False)
        self.assertEqual(self.reader.read(self.tracker.scan(invalid)), {})
        self.assertFalse(self.reader.cache)

    def test_synthetic_pack(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            batch = root / "steam-test"
            batch.mkdir()
            data = dict(schema=1, source="steam", calibration_id=batch.name, base=[320,132],
                        dpi=96, frames=["steam-test/a.png", "steam-test/b.png"],
                        regions={"dora": [0,0,320,132]})

            def run():
                for path in (root / "current.json", batch / "manifest.json"):
                    path.write_text(json.dumps(data), encoding="utf8")
                return inspect_pack(root, {"dora": model})

            for path in data["frames"]:
                (root / path).write_bytes(cv2.imencode(".png", render(["1p"]))[1].tobytes())
            self.assertEqual(run()["recognized"], {"dora": 1})
            for bad in ("../a.png", "steam-other/a.png", "C:/a.png", "steam-test/../a.png"):
                data["frames"] = [bad]
                with self.assertRaises(ValueError):
                    run()
