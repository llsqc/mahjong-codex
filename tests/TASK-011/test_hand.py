from dataclasses import replace
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import cv2
import numpy as np

from src.capture import Frame
from src.vision.hand import HandReader, Templates
from src.vision.hand.capture import collect, detect_hand, review, stable_region
from src.vision.hand.review import Review, ReviewCancelled, rectangle, STEPS
import tkinter as tk
from types import SimpleNamespace
from src.vision.hand.evaluate import evaluate
from src.vision.hand.package import publish, read_batch
from src.vision.regions import Anchor, SteamRegions

CODES = "5m 0m 5p 0p 5s 0s 1z 2z 3z 4z 5z 6z 7z".split()
RECT = (-90, 80, 1000, 560)
LAYOUT = {"hand": [50, 460, 650, 72], "draw": [720, 460, 50, 72]}


def face(code):
    image = np.full((72, 50, 3), 240, np.uint8)
    color = (5, 5, 220) if code.startswith("0") else (20, 20, 20)
    cv2.putText(image, code.replace("0", "5"), (5, 44), cv2.FONT_HERSHEY_SIMPLEX, .9, color, 3)
    return image


def scene(row=CODES, draw="5p"):
    image = np.full((560, 1000, 3), 52, np.uint8)
    image[460:532, 50:700] = np.hstack([face(c) for c in row])
    image[460:532, 720:770] = face(draw)
    return image


def frame(i, image):
    return Frame(i, i, RECT, 144, image, True)


class ReaderTests(unittest.TestCase):
    def setUp(self):
        self.bank = Templates((c, face(c)) for c in CODES)
        self.reader = HandReader(self.bank, "steam-001")
        self.tracker = SteamRegions(RECT[2:], {k: tuple(v) for k,v in LAYOUT.items()},
                                    lambda _: Anchor((0, 0, *RECT[2:]), .97), full_interval=4)

    def read(self, i, image):
        return self.reader.read(self.tracker.scan(frame(i, image)))

    def test_animation_order_and_cache(self):
        a, b = scene(), scene(draw="5s")
        self.assertIsNone(self.read(1, a)[0].value)
        hand, draw = self.read(2, a)
        self.assertEqual(hand.value, (*CODES, "5p"))
        self.assertEqual(draw.value, "5p")
        self.assertEqual(draw.calibration_id, "steam-001")
        self.assertEqual(hand.confidence, .97)
        self.assertEqual(self.read(3, a)[0].value, hand.value)
        self.assertIsNone(self.read(4, b)[0].value)
        self.assertEqual(self.read(5, b)[1].value, "5s")
        self.assertIsNone(self.read(5, a)[0].value)
        self.assertIsNone(self.read(7, a)[0].value)
        self.assertIsNone(self.reader.read(self.tracker.scan(Frame(8,8,RECT,144,None,False)))[0].value)

    def test_ambiguous_and_unknown(self):
        tied = Templates([("5m", face("5m")), ("0m", face("5m"))])
        self.assertIsNone(tied.match(face("5m"))[0])
        image = scene()
        image[460:532, 720:770] = 0
        self.read(1, image)
        self.assertIsNone(self.read(2, image)[0].value)

    def test_five_copies(self):
        image = scene(["5m"]*3 + ["0m"] + CODES[4:], "5m")
        self.read(1, image)
        self.assertIsNone(self.read(2, image)[0].value)

    def test_short_row_no_draw(self):
        tracker = SteamRegions(RECT[2:], {"hand": (50,460,200,72)},
                               lambda _: Anchor((0,0,*RECT[2:]), 1))
        reader = HandReader(self.bank, "steam-002", count=4, draw=False)
        for i in range(2):
            hand, draw = reader.read(tracker.scan(frame(i, scene())))
        self.assertEqual(hand.value, tuple(CODES[:4]))
        self.assertIsNone(draw.value)


class LocalTests(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.frames = [frame(i, scene()) for i in range(3)]

    def test_detect(self):
        image = scene()
        for i in range(13):
            image[460:532, 50+50*i:52+50*i] = 0
        self.assertEqual(detect_hand([frame(0, image)])["draw"], LAYOUT["draw"])
        with self.assertRaises(ValueError):
            detect_hand(self.frames)

    def make_review(self):
        root = tk.Tk()
        root.withdraw()
        root.winfo_screenwidth = lambda: 1600
        root.winfo_screenheight = lambda: 1000
        self.addCleanup(root.destroy)
        return Review(root, self.frames, stable_region)

    def select(self, ui, name, rect):
        ui.step(list(STEPS).index(name))
        x, y, w, h = rect
        ui.begin(SimpleNamespace(x=x, y=y))
        ui.finish(SimpleNamespace(x=x+w, y=y+h))
        ui.save()

    def test_local_review(self):
        self.assertEqual(len(STEPS), 18)
        ui = self.make_review()
        for name, rect in [("hand", LAYOUT["hand"]), ("center", (500,210,100,80)),
                           ("river_0", (480,310,100,80))]:
            self.select(ui, name, rect)
        ui.show_mask()
        self.assertEqual(ui.photo.get(10, 10), (0, 0, 0))
        with patch("tkinter.messagebox.askyesno", side_effect=[False, True]):
            ui.approve()
            self.assertIsNone(ui.result)
            ui.approve()
        self.assertEqual(set(ui.result), {"hand", "center", "river_0"})
        publish(self.root, self.frames, ui.result)
        _, images = read_batch(self.root)
        self.assertFalse(images[0][:,720:].any())

    def test_undo_replacement_and_delete(self):
        ui = self.make_review()
        self.select(ui, "hand", LAYOUT["hand"])
        self.select(ui, "hand", [50,460,400,72])
        ui.undo()
        self.assertEqual(ui.regions["hand"], LAYOUT["hand"])
        ui.remove()
        self.assertFalse(ui.regions)
        ui.undo()
        self.assertEqual(ui.regions["hand"], LAYOUT["hand"])

    def test_escape_and_close(self):
        ui = self.make_review()
        self.select(ui, "hand", LAYOUT["hand"])
        ui.begin(SimpleNamespace(x=10, y=10))
        ui.finish(SimpleNamespace(x=30, y=30))
        with patch("tkinter.messagebox.askyesno", side_effect=[False, False, True]) as ask:
            ui.show_mask()
            self.assertFalse(ui.preview)
            ui.escape(None)
            self.assertIsNone(ui.pending)
            ui.show_mask()
            ui.escape(None)
            self.assertFalse(ui.preview)
            ui.approve()
            ask.assert_not_called()
            ui.escape(None)
            ui.close("close")
            self.assertEqual(ui.regions["hand"], LAYOUT["hand"])
            ui.close("confirmed")
            self.assertIn("confirmed", ui.reason)
            self.assertIsNone(ui.result)
            self.assertTrue(all(c.kwargs["default"] == "no" for c in ask.call_args_list))

    def test_cancel_never_publishes(self):
        (self.root / "CAPTURE_READY").touch()
        with patch("src.vision.hand.capture.select_window", return_value=1), patch(
                "src.capture.windows.WindowSource") as source, patch(
                "src.vision.hand.capture.run", side_effect=ReviewCancelled("cancelled")):
            source.return_value.read.side_effect = self.frames
            with self.assertRaisesRegex(ReviewCancelled, "cancelled"):
                collect(self.root, review)
        self.assertFalse(list(self.root.iterdir()))

    def test_reverse_drag(self):
        self.assertEqual(rectangle((51, 25), (-4, 2), (50, 30), (100, 60)), [0,4,100,46])

    def test_reject_unstable_empty_and_outside(self):
        self.frames[1].pixels[460,50] = 0
        self.assertFalse(stable_region(self.frames, "hand", LAYOUT["hand"]))
        self.assertTrue(stable_region(self.frames, "draw", LAYOUT["draw"]))
        with self.assertRaises(ValueError):
            stable_region(self.frames, "hand", [-1,0,40,40])
        for f in self.frames:
            f.pixels[:10,:10] = 0
        with self.assertRaises(ValueError):
            publish(self.root, self.frames, {"draw": LAYOUT["draw"], "center": [0,0,10,10]})

    def test_preflight_preserves_marker(self):
        marker = self.root / "CAPTURE_READY"
        marker.touch()
        with patch("tkinter.Tk", side_effect=tk.TclError()), patch(
                "src.vision.hand.capture.select_window") as select:
            with self.assertRaises(ReviewCancelled):
                collect(self.root)
            select.assert_not_called()
            self.assertTrue(marker.exists())

    def test_no_marker(self):
        with patch("src.vision.hand.capture.select_window") as select:
            with self.assertRaisesRegex(RuntimeError, "not_ready"):
                collect(self.root)
            select.assert_not_called()

    def test_occluded(self):
        marker = self.root / "CAPTURE_READY"
        marker.touch()
        with patch("src.vision.hand.capture.select_window", return_value=1), patch(
                "src.capture.windows.WindowSource") as source:
            source.return_value.read.return_value = Frame(1,1,RECT,144,None,False,"occluded")
            with self.assertRaisesRegex(RuntimeError, "occluded"):
                collect(self.root)
            self.assertTrue(marker.exists())
            self.assertFalse((self.root / "current.json").exists())

    def test_one_shot(self):
        marker = self.root / "CAPTURE_READY"
        marker.touch()
        with patch("src.vision.hand.capture.select_window", return_value=1), patch(
                "src.capture.windows.WindowSource") as source:
            source.return_value.read.side_effect = self.frames
            collect(self.root, lambda _: LAYOUT)
            self.assertFalse(marker.exists())
            source.return_value.close.assert_called_once()
            self.assertEqual(source.return_value.read.call_count, 3)

    def test_mask_and_atomicity(self):
        info = publish(self.root, self.frames, LAYOUT)
        data, images = read_batch(self.root)
        self.assertEqual(info, data)
        self.assertFalse(images[0][:460].any())
        self.assertFalse(images[0][:,700:720].any())
        self.assertTrue(np.array_equal(images[0][460:532,50:700], scene()[460:532,50:700]))
        with patch("src.vision.hand.package.os.replace", side_effect=OSError):
            with self.assertRaises(OSError):
                publish(self.root, self.frames, LAYOUT)
        self.assertEqual(read_batch(self.root)[0], info)
        self.assertEqual(publish(self.root, self.frames, LAYOUT)["calibration_id"], "steam-003")

    def test_bad_inputs(self):
        for layout in ({"chat": [1,1,5,5]}, {"hand": [1,1,1000,560]}, {}):
            with self.assertRaises(ValueError):
                publish(self.root, self.frames, layout)
        for f in (replace(self.frames[1], dpi=96), frame(1, scene(draw="5s"))):
            with self.assertRaises(ValueError):
                publish(self.root, [self.frames[0], f], LAYOUT)
        self.assertFalse((self.root/"current.json").exists())

    def test_paths(self):
        data = publish(self.root, self.frames, LAYOUT)
        for name in ("../frame.png", "steam-002/frame.png", "C:/x.png", "steam-001/../x.png"):
            data["frames"] = [name]
            (self.root/"steam-001/manifest.json").write_text(json.dumps(data))
            with self.assertRaises(ValueError):
                read_batch(self.root, "steam-001")

    def test_benchmark(self):
        rng = np.random.default_rng(11)
        labels = []
        codes = [str(n)+s for s in "mps" for n in range(10)] + CODES[6:]
        for i in range(40):
            if i < 3:
                sequence = (codes + codes)[i*14:i*14+14]
            else:
                sequence = list(map(str, rng.permutation(codes)[:14]))
            row, draw = sequence[:13], sequence[-1]
            image = scene(row, draw)
            if i >= 3:
                image = cv2.add(image, rng.integers(0, 9, image.shape, dtype=np.uint8))
            if i == 39:
                image[460:532,720:770] = 32
            info = publish(self.root, [frame(j, image) for j in range(3)], LAYOUT)
            labels.append(dict(match=str(i), split="test" if i >= 3 else "train",
                               batch=info["calibration_id"], row=row, draw=draw))
        metrics = evaluate(labels, self.root)
        print(metrics)
        self.assertEqual((metrics["correct"], metrics["rejected"]), (36, 1))
        labels[3]["match"] = "0"
        with self.assertRaises(ValueError):
            evaluate(labels, self.root)
