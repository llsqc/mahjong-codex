"""Synthetic packs only. No access to the published calibration root."""
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import cv2
import numpy as np

from src.vision.table import REGIONS, probe
from test_table import model, render, tiles
from src.vision.table import Faces


class PackTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.batch = self.root / "steam-test"
        self.batch.mkdir()
        self.data = dict(schema=1, source="steam", calibration_id=self.batch.name,
                         base=[320, 132], dpi=120, frames=[],
                         regions={"river_0": [0, 0, 320, 132]})
        self.frame(render(["1m"]))
        self.frame(render(["1m"]))
        self.publish()

    def frame(self, image):
        index = len(self.data["frames"])
        path = f"steam-test/{index}.png"
        (self.root / path).write_bytes(cv2.imencode(".png", image)[1].tobytes())
        self.data["frames"].append(path)

    def publish(self):
        for path in (self.root / "current.json", self.batch / "manifest.json"):
            path.write_text(json.dumps(self.data), encoding="utf8")

    def test_all_public_regions(self):
        self.data["frames"] = []
        self.data["base"] = [960, 960]
        self.data["regions"] = {}
        canvas = np.zeros((960, 960, 3), np.uint8)
        for index, name in enumerate(REGIONS):
            seat = 0 if name == "dora" else int(name[-1])
            line = "1m >0p" if name.startswith("river") else (
                ">1s 2s 3s" if name.startswith("meld") else "2z back")
            image = render([line], seat)
            x, y = index % 3 * 320, index // 3 * 320
            h, w = image.shape[:2]
            canvas[y:y+h, x:x+w] = image
            self.data["regions"][name] = [x, y, w, h]
        self.frame(canvas)
        self.frame(canvas)
        self.publish()
        result = probe.inspect_pack(self.root, dict.fromkeys(REGIONS, model),
                                    expected_id="steam-test")
        self.assertEqual(result["recognized"], dict.fromkeys(REGIONS, 1))
        self.assertEqual(result["missing"], [])
        self.assertEqual(result["unmodeled"], [])

    def test_pixels_outside_declared_regions(self):
        self.data["regions"] = {"river_0": [0, 0, 319, 132]}
        self.publish()
        with self.assertRaises(ValueError):
            probe.inspect_pack(self.root)

    def test_mixed_regions_keep_independent_status(self):
        self.data["frames"] = []
        self.data["base"] = [320, 528]
        self.data["regions"] = {name: [0, i*132, 320, 132] for i, name in enumerate(
            ("river_0", "river_2", "meld_0", "dora"))}
        image = np.vstack([render(["1m"]), render(["1p"], 2), render(["1s"]), render(["2z"])])
        self.frame(image)
        self.frame(image)
        self.publish()
        result = probe.inspect_pack(self.root, {"river_0": model, "river_2": None,
                                               "meld_0": model})
        status = result["diagnostics"]
        self.assertEqual(status["river_0"]["counts"], {"pending": 1, "recognized": 1})
        self.assertEqual(status["river_2"]["latest"], "unmodeled")
        self.assertEqual(status["dora"]["latest"], "unmodeled")
        self.assertEqual(status["meld_0"]["latest"], "rejected")
        self.assertEqual(status["meld_1"]["counts"], {"missing": 2})
        self.assertEqual(result["recognized"], {"river_0": 1, "meld_0": 0})
        self.assertEqual(set(status), set(REGIONS))
        self.assertTrue(all(sum(item["counts"].values()) == 2 for item in status.values()))

    def test_known_empty_then_masked(self):
        background = render([])
        background[0, 0] += 1
        self.data["frames"] = []
        for image in (background, background, background + 1, background + 1,
                      np.zeros_like(background)):
            self.frame(image)
        self.publish()
        result = probe.inspect_pack(self.root, {"river_0": Faces(tiles, background)})
        status = result["diagnostics"]["river_0"]
        self.assertEqual(status["counts"], {"pending": 2, "empty": 1, "rejected": 1, "masked": 1})
        self.assertEqual(status["latest"], "masked")

    def test_only_hand(self):
        self.data["regions"] = {"hand": [0, 0, 320, 132]}
        self.publish()
        result = probe.inspect_pack(self.root)
        self.assertEqual(result["missing"], sorted(REGIONS))
        self.assertEqual(result["usable"], {})
        self.assertIsNone(result["recognized"])

    def test_redacted_and_recovery(self):
        for image in [np.zeros((132, 320, 3), np.uint8), render([]), render(["2m"])]:
            self.frame(image)
            self.frame(image)
        self.publish()
        result = probe.inspect_pack(self.root, {"river_0": model})
        for key, count in dict(masked=2, uniform=4, stable=4, usable=2, recognized=2,
                               max_black_fraction=1).items():
            self.assertEqual(result[key], {"river_0": count})

    def test_partial_black_and_motion(self):
        image = render(["1m"])
        image[:, :160] = 0
        self.frame(image)
        self.publish()
        result = probe.inspect_pack(self.root)
        self.assertEqual(result["max_black_fraction"], {"river_0": .5})
        self.assertEqual(result["stable"], {"river_0": 1})
        self.assertEqual(result["unmodeled"], ["river_0"])

    def test_stable_partial_mask_rejected(self):
        image = render(["1m"])
        image[:, 30:] = 0
        self.frame(image)
        self.frame(image)
        self.publish()
        result = probe.inspect_pack(self.root, {"river_0": model})
        self.assertEqual(result["partial"], {"river_0": 2})
        self.assertEqual(result["stable"], {"river_0": 2})
        self.assertEqual(result["usable"], {"river_0": 1})
        self.assertEqual(result["recognized"], {"river_0": 1})

    def test_pin_before_decode(self):
        with patch.object(probe, "decode") as decode:
            with self.assertRaisesRegex(ValueError, "version_changed"):
                probe.inspect_pack(self.root, expected_id="steam-other")
            decode.assert_not_called()

    def test_pointer_replaced_mid_read(self):
        decode = probe.decode

        def rotate(*args):
            (self.root / "current.json").write_text("{}", encoding="utf8")
            return decode(*args)

        with patch.object(probe, "decode", side_effect=rotate):
            result = probe.inspect_pack(self.root, expected_id="steam-test")
        self.assertEqual(result["calibration_id"], "steam-test")
        self.assertEqual(result["stable"], {"river_0": 1})

    def test_invalid_regions(self):
        for name, box in [("river_4", [0, 0, 1, 1]), ("meld_3", [-1, 0, 1, 1]),
                          ("dora", [319, 0, 2, 1]), ("river_0", [0, 0, True, 1])]:
            self.data["regions"] = {name: box}
            self.publish()
            with self.assertRaises(ValueError):
                probe.inspect_pack(self.root)

    def test_duplicate_names(self):
        self.data["frames"][1] = "steam-test/0.PNG"
        self.publish()
        with self.assertRaises(ValueError):
            probe.inspect_pack(self.root)
        (self.root / "current.json").write_text('{"schema":1,"schema":1}', encoding="utf8")
        with self.assertRaises(ValueError):
            probe.inspect_pack(self.root)

    def test_manifest_mismatch_and_wrong_size(self):
        self.data["base"] = [321, 132]
        self.publish()
        with self.assertRaises(ValueError):
            probe.inspect_pack(self.root)
        (self.batch / "manifest.json").write_text("{}", encoding="utf8")
        with self.assertRaises(ValueError):
            probe.inspect_pack(self.root)
