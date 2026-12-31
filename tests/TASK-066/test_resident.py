import statistics
import sys
import threading
import time
import unittest
from concurrent.futures import ThreadPoolExecutor
from dataclasses import replace
from pathlib import Path
from unittest.mock import patch

from src import akagi
from src.akagi import resident
from src.replay import Replay

# Reuse 021 synthetic inputs and independent 018 rule enumeration.
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "TASK-021"))
try:
    from test_adapter import DRAW, fixture, legal, opening
finally:
    sys.path.pop(0)


def checkpoints():
    rows = [opening(), DRAW, dict(type="end_kyoku"), opening("S"), DRAW]
    long = list(Replay("long", 0, "hanchan").play(rows))
    rows = [opening(seat=1), DRAW, dict(type="dahai", actor=0, pai="5m", tsumogiri=False)]
    call = list(Replay("call", 1, "hanchan").play(rows))[-1]
    rows = [opening(), DRAW, dict(type="dahai", actor=0, pai="9m", tsumogiri=True)]
    for actor, tile in enumerate(("8p", "8s", "E"), 1):
        rows.extend([dict(type="tsumo", actor=actor, pai="?"),
                     dict(type="dahai", actor=actor, pai=tile, tsumogiri=True)])
    second = list(Replay("case", 0, "east_only").play([*rows, DRAW]))[-1]
    return [fixture(), long[1], long[-1], call, second]


def timed(fn, args):
    start = time.perf_counter()
    ref = fn(*args, timeout_ms=5000)
    return ref, (time.perf_counter() - start) * 1000


@unittest.skipUnless(akagi.WORKER.exists(), "build local worker first")
class NativeCPU(unittest.TestCase):
    def test_real_restart(self):
        p = fixture()
        args = p, p.decision_id, legal(p)
        with resident.ResidentClient() as client:
            before = client.decide(*args)
            child = client._process
            child.kill()
            child.wait()
            self.assertEqual(before, client.decide(*args))
            self.assertIsNot(child, client._process)
            self.assertTrue(child.stdin.closed and child.stdout.closed)

    def test_alternating(self):
        cases = [(p, p.decision_id, legal(p)) for p in checkpoints()]
        for offset in (0, 1):
            singles, warm = [], []
            with resident.ResidentClient() as client:
                for i in range(21):
                    args = cases[(i + offset) % len(cases)]
                    expected, single_ms = timed(akagi.decide, args)
                    actual, ms = timed(client.decide, args)
                    self.assertEqual(expected, actual)
                    self.assertEqual(actual.decision_id, args[1])
                    self.assertLessEqual(set(actual.ranked),
                                         {a.id for a in args[2].require_complete()})
                    if not i:
                        process = client._process
                        first = ms
                    else:
                        self.assertIs(process, client._process)
                        warm.append(ms)
                    singles.append(single_ms)
                    print(args[1], actual.ranked, round(single_ms, 2), round(ms, 2))
            self.assertIsNotNone(process.poll())
            self.assertTrue(process.stdin.closed and process.stdout.closed)
            print("first, warm median/max, single median",
                  *(round(v, 2) for v in (first, statistics.median(warm), max(warm),
                                          statistics.median(singles))))


STUB = """
import json, os, sys, time
mode = sys.argv[1]
for line in sys.stdin:
    frame = json.loads(line)
    serial = frame['serial']
    if mode == 'exit':
        os._exit(2)
    if mode == 'hang':
        time.sleep(20)
    move = dict(kind='discard', tile='9m', tsumogiri=True)
    if mode == 'illegal':
        move['tile'] = '8m'
    did = frame['request']['decision_id'] if mode != 'wrong' else 'other/1/1'
    reply = dict(decision_id=did, first=move, ranked=[move])
    print(json.dumps(dict(serial=serial - (mode == 'old'), reply=reply)), flush=True)
"""


class Faults(unittest.TestCase):
    def setUp(self):
        self.client = resident.ResidentClient()
        self.addCleanup(self.client.close)
        p = fixture()
        self.args = p, p.decision_id, legal(p)

    def mode(self, mode):
        self.client._command = [sys.executable, "-B", "-c", STUB, mode]

    def fail_call(self, code, **options):
        with self.assertRaisesRegex(akagi.AdapterError, "^" + code + "$"):
            self.client.decide(*self.args, **options)
        self.assertIsNone(self.client._process)

    def test_invalid_before_launch(self):
        p, did, actions = self.args
        for args in ((p, did + "x", actions), (p, did, replace(actions, reasons=("gap",)))):
            with self.assertRaisesRegex(akagi.AdapterError, "invalid"):
                self.client.decide(*args)
        self.assertEqual(self.client._serial, 0)

    def test_faults_and_restart(self):
        for mode, code in (("exit", "unavailable"), ("illegal", "invalid"),
                           ("wrong", "invalid"), ("old", "invalid"), ("hang", "timeout")):
            self.mode(mode)
            self.fail_call(code, timeout_ms=150 if mode == "hang" else 3000)
        self.mode("ok")
        self.assertEqual(self.client.decide(*self.args).decision_id, self.args[1])
        process = self.client._process
        process.kill()
        process.wait()
        self.assertEqual(self.client.decide(*self.args).decision_id, self.args[1])
        self.assertIsNot(process, self.client._process)

    def test_late_valid_response(self):
        self.mode("ok")
        original = resident._round_trip
        def late(*args):
            line = original(*args)
            clock.return_value = 5
            return line
        with patch.object(resident, "_round_trip", late), patch.object(
                akagi.time, "monotonic", return_value=0) as clock:
            self.fail_call("timeout")
        self.assertEqual(self.client.decide(*self.args).decision_id, self.args[1])

    def test_cancel_queue_and_close(self):
        self.mode("hang")
        cancel = threading.Event()
        started = threading.Event()
        original = resident._round_trip
        def signal(*args):
            started.set()
            return original(*args)
        with patch.object(resident, "_round_trip", signal), ThreadPoolExecutor(1) as pool:
            for stop in (cancel.set, self.client.close):
                started.clear()
                cancel.clear()
                job = pool.submit(self.client.decide, *self.args, timeout_ms=5000, cancel=cancel)
                self.assertTrue(started.wait(2))
                process = self.client._process
                with self.assertRaisesRegex(akagi.AdapterError, "timeout"):
                    self.client.decide(*self.args, timeout_ms=30)
                self.assertIsNone(process.poll())
                stop()
                with self.assertRaisesRegex(akagi.AdapterError, "cancelled"):
                    job.result(2)
                self.assertIsNotNone(process.poll())
                self.assertTrue(process.stdin.closed and process.stdout.closed)
        self.client.close()
        self.fail_call("unavailable")
