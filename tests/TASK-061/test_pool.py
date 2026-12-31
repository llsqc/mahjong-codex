import importlib
import random
import threading
import time
import unittest
from unittest.mock import patch

from src.mahjong.lookahead import search
from src.mahjong.lookahead._distance import make_distance
from src.mahjong.search import SearchPool
from src.mahjong.shanten import calculate

fixture = importlib.import_module("tests.TASK-058.test_search")
snapshot, actions, reds = fixture.snapshot, fixture.ACTIONS, fixture.REDS


def submit(pool, version, state=None, candidates=actions, hand="h", **options):
    controls = dict(time_ms=10000, max_probes=100000, reds=reds)
    pool.submit(version, "match", hand, state or snapshot(), candidates,
                **{**controls, **options})


def wait(pool, version):
    end = time.monotonic() + 12
    while time.monotonic() < end:
        update = pool.poll(version)
        if update.result.status != "running":
            return update
        time.sleep(.0005)
    raise AssertionError("worker stalled")


class Tests(unittest.TestCase):
    def test_distance(self):
        rng = random.Random(61)
        deck = [f"{i}{s}" for s in "mpsz" for i in range(1, 8 if s == "z" else 10)] * 4
        groups = []
        for size in range(5):
            minimum = make_distance(groups)
            for i in range(50):
                hand = tuple(sorted(rng.sample(deck, 13 + i % 2 - 3 * size)))
                self.assertEqual(minimum(hand), calculate(hand, groups).minimum)
            tile = str(size + 1) + "z"
            groups.append(dict(kind="pon", target=1, tile=tile, consumed=[tile, tile]))
            for _ in range(3):
                deck.remove(tile)
        minimum = make_distance(())
        for hand in ("1m 9m 1s 9s 1p 9p 1z 2z 3z 4z 5z 6z 7z",
                     "1m 1m 4m 4m 6p 6p 7p 7p 2s 2s 9s 9s 5z 5z"):
            tiles = tuple(hand.split())
            self.assertEqual(minimum(tiles), calculate(tiles).minimum)

    def test_cache_identity_capacity_and_reorder(self):
        with SearchPool(2) as pool:
            state = snapshot(remaining=0, rule_profile="a")
            def run(v, hit=False, **kwargs):
                submit(pool, v, kwargs.pop("state", state), **kwargs)
                u = wait(pool, v)
                self.assertTrue(u.result.complete)
                self.assertEqual((u.cache_hit, u.result.probes == 0), (hit, hit))
                return u.result.projections
            first = run(1)
            run(2, reds=None)
            self.assertEqual(run(3, True, candidates=actions[::-1]), first[::-1])
            run(4, state=snapshot(remaining=0, rule_profile="b"))
            run(5, True)
            run(6, reds=None)
            run(7, state=snapshot(remaining=0, rule_profile="a", honba=1))
            run(8, candidates=actions[:1])
            run(9, candidates=actions[:1], hand="next")
            run(10, candidates=actions[:1])
            with self.assertRaises(ValueError):
                submit(pool, 9)

    def test_priority_partial_not_cached(self):
        with SearchPool() as pool:
            state = snapshot(remaining=0)
            order = actions[::-1]
            one = search(state, order[:1], max_probes=100, reds=reds)
            submit(pool, 1, state, order, max_probes=one.probes)
            r = wait(pool, 1).result
            self.assertFalse(r.complete)
            self.assertEqual(r.projections, one.projections)
            submit(pool, 2, state, order)
            u = wait(pool, 2)
            self.assertTrue(u.result.complete)
            self.assertFalse(u.cache_hit)

    def test_deadlines(self):
        ticks = iter(i / 100000 for i in range(2000))
        with SearchPool(clock=ticks.__next__) as pool:
            submit(pool, 1, time_ms=10)
            update = wait(pool, 1)
            self.assertEqual(update.result.status, "timeout")
            self.assertLessEqual(update.elapsed_ms, 10.02)
            self.assertFalse(update.result.complete)
            for v, limits in enumerate((dict(time_ms=0), dict(max_probes=0)), 2):
                submit(pool, v, **limits)
                self.assertEqual(pool.poll(v).result.status, "budget")
                self.assertEqual(pool.poll(v).result.probes, 0)

    def test_worker_progress_and_late_return(self):
        entered, release = threading.Event(), threading.Event()
        threads = []
        def paused(*args, **kwargs):
            threads.append(threading.get_ident())
            progress = kwargs["on_progress"]
            def checkpoint(result):
                progress(result)
                if not entered.is_set():
                    entered.set()
                    release.wait(4)
            kwargs["on_progress"] = checkpoint
            kwargs["cancelled"] = lambda: False  # force a late complete return
            return search(*args, **kwargs)
        with patch("src.mahjong.search.search", paused), SearchPool() as pool:
            state = snapshot(remaining=0)
            submit(pool, 1, state, actions[::-1])
            try:
                self.assertTrue(entered.wait(3))
                self.assertNotEqual(threads[0], threading.get_ident())
                partial = pool.poll(1).result
                self.assertEqual(partial.status, "running")
                self.assertEqual([p.action_id for p in partial.projections], [actions[1].id])
                submit(pool, 2, state, hand="next")
                self.assertIsNone(pool.poll(1))
                self.assertFalse(pool.cancel(1))
                self.assertTrue(pool.cancel(2))
                self.assertEqual(pool.poll(2).result.status, "cancelled")
                submit(pool, 3, state)
                submit(pool, 4, state)
            finally:
                release.set()
            u = wait(pool, 4)
            self.assertTrue(u.result.complete)
            self.assertFalse(u.cache_hit)
            self.assertEqual(len(threads), 2)
            self.assertIsNone(pool.poll(3))

    def test_cancel_in_flight(self):
        entered, release = threading.Event(), threading.Event()
        def paused(*args, **kwargs):
            entered.set()
            release.wait(4)
            return search(*args, **kwargs)
        with patch("src.mahjong.search.search", paused), SearchPool() as pool:
            submit(pool, 1)
            try:
                self.assertTrue(entered.wait(3))
                self.assertTrue(pool.cancel(1))
                self.assertFalse(pool.cancel(1))
                self.assertEqual(pool.poll(1).result.status, "cancelled")
            finally:
                release.set()
            submit(pool, 2, state=snapshot(remaining=0))
            self.assertTrue(wait(pool, 2).result.complete)

    def test_invalid_and_close(self):
        with SearchPool() as pool:
            submit(pool, 1, candidates=actions * 2, state=snapshot(remaining=0))
            self.assertEqual(wait(pool, 1).result.status, "invalid")
            submit(pool, 2, state=snapshot(remaining=0))
            self.assertTrue(wait(pool, 2).result.complete)
            submit(pool, 3)
        pool.close()
        self.assertFalse(pool._worker.is_alive())
        self.assertIsNone(pool.poll(3))
        self.assertFalse(pool._cache)
        with self.assertRaises(RuntimeError):
            submit(pool, 4)
