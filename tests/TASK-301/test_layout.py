import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

from check_layout import validate


HERE = Path(__file__).resolve().parent
EXAMPLE = (HERE / "example.json").read_text(encoding="utf-8")


def layout(w=1120, h=760, dpi=96):
    data = json.loads(EXAMPLE)
    data["dpi"] = dpi
    data["viewport_dip"] = [w, h]

    def pixels(values):
        return [round(v * dpi / 96) for v in values]

    data["client_px"] = pixels([w, h])
    for name, box in data["bands"].items():
        box[2] = w
        if name == "bottom":
            box[3] = h - box[1]
        data["bands"][name] = pixels(box)
    for item in data["items"].values():
        item["rect"] = pixels(item["rect"])
    return data


class GeometryTests(unittest.TestCase):
    def test_viewports(self):
        for w, h in [(1440, 900), (1120, 760), (960, 720)]:
            for dpi in (96, 120, 168):
                with self.subTest(w=w, h=h, dpi=dpi):
                    validate(layout(w, h, dpi))

    def test_rounding_and_shared_edge(self):
        data = layout(dpi=120)
        data["client_px"][0] += 1
        emergency = data["items"]["emergency"]
        emergency["rect"][0] = 650  # exact right edge of stop
        emergency["need_dip"][0] = 184.8  # 231 px requested, 230 available
        validate(data)
        emergency["need_dip"][0] = 185.6
        with self.assertRaisesRegex(ValueError, "emergency: clipped width"):
            validate(data)

    def test_invalid(self):
        cases = [
            ("dpi", 0, "dpi"),
            ("dpi", 168, "mismatch"),
            ("viewport_dip", [1120, 762], "mismatch"),
            ("bands.middle", [0, 110, 1120, 520], "middle: overlap"),
            ("bands.bottom", [0, 640, 1121, 120], "bottom: empty or outside"),
            ("items.stop.rect", [411, 660, 120, 52], "stop overlaps items.emergency"),
            ("items.preview.rect", [10, 180, 580, 470], "preview.rect: empty or outside"),
            ("items.target.band", "other", "target.band"),
            ("items.status.need_dip", [140, 32], "status: clipped width"),
            ("items.emergency.need_dip", [150, 56], "emergency: clipped height"),
            ("items.start.rect", [10, 660, 0, 52], "start.rect"),
            ("client_px", [True, 760], "client_px"),
            ("items.mode.need_dip", [float("nan"), 12], "mode.need_dip"),
            ("items.faults.rect", [0, 1, 2], "faults.rect"),
            ("items.detect.band", [], "detect.band"),
            ("items.events", None, "events"),
        ]
        for field, value, reason in cases:
            with self.subTest(field=field):
                data = layout()
                target = data
                *parents, name = field.split(".")
                for key in parents:
                    target = target[key]
                target[name] = value
                with self.assertRaisesRegex(ValueError, reason):
                    validate(data)

    def test_order(self):
        data = layout()
        bands = data["bands"]
        bands["top"], bands["bottom"] = bands["bottom"], bands["top"]
        with self.assertRaisesRegex(ValueError, "wrong order"):
            validate(data)

    def test_required_items(self):
        for name in layout()["items"]:
            with self.subTest(name=name):
                data = layout()
                del data["items"][name]
                with self.assertRaisesRegex(ValueError, f"items.{name}: missing"):
                    validate(data)

    def test_cli(self):
        scratch = HERE.parents[1] / "scratch"
        scratch.mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(dir=scratch) as tmp:
            path = Path(tmp) / "fixture.json"
            for content, code, marker in [
                (EXAMPLE, 0, "PASS synthetic geometry only"),
                ("{", 1, "FAIL"),
                ('{"dpi":96,"dpi":120}', 1, "duplicate"),
                (EXAMPLE.replace('"emergency"', '"other"'), 1, "emergency: missing"),
            ]:
                with self.subTest(marker=marker):
                    path.write_text(content, encoding="utf-8")
                    result = subprocess.run(
                        [sys.executable, "-B", HERE / "check_layout.py", path],
                        capture_output=True, text=True, check=False)
                    self.assertEqual(result.returncode, code)
                    self.assertIn(marker, result.stderr if code else result.stdout)


if __name__ == "__main__":
    unittest.main()
