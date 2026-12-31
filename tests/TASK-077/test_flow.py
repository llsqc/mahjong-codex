import json
import unittest
from dataclasses import replace
from threading import Event

from demo import Example, FORMATS, Matcher, MockCodex, Tracker
from src.domain import Reference


class Blocked(MockCodex):
    def __init__(self):
        super().__init__("normal")
        self.entered, self.exited = Event(), Event()

    def decide(self, request, legal, **options):
        self.entered.set()
        if options["cancel"].wait(3):
            self.exited.set()
        return super().decide(request, legal, **options)


class WebFlow(unittest.TestCase):
    def make(self, fmt="east_only", **options):
        demo = Example(fmt, **options)
        self.addCleanup(demo.flow.close)
        return demo

    def test_formats_review_duplicate_and_privacy(self):
        for fmt in FORMATS:
            d = self.make(fmt)
            self.assertEqual(d.push(d.events[:3]), [])
            d.client.now = .25
            d.tail.append(seen=.25)
            d.tail.rows[-1]["data"]["meta"] = "PRIVATE_SENTINEL"
            d.tail.rows.append(d.tail.rows[-1])
            shown, = d.until(bool)
            request, = d.client.requests
            self.assertEqual(request.state.match_format, fmt)
            self.assertEqual(shown.decision_id, request.akagi.decision_id)
            self.assertEqual((shown.elapsed_ms, shown.source), (250, "cloud"))
            self.assertEqual(d.flow.poll(), [])
            self.assertEqual(d.push([d.events[3], dict(type="end_game")]), [])
            report = d.flow.reviews[0].report()
            turn, = report["turns"]
            self.assertEqual(turn["player"], turn["displayed"])
            self.assertIsNotNone(turn["player"])
            self.assertNotIn("PRIVATE_SENTINEL", json.dumps([request.to_dict(), report]))
            self.assertEqual(len(d.client.requests), 1)

    def test_early_response_after_historical_opening(self):
        d = self.make()
        d.push(d.events[:2], live=False)
        d.tail.append()
        d.push([d.events[2]])
        self.assertEqual(d.until(bool)[0].decision_id, "web-1/1/1")

    def test_missing_and_late_reference(self):
        for fmt in FORMATS:
            for late in (False, True):
                d = self.make(fmt)
                d.push(d.events[:3])
                d.client.now = 3.5
                if late:
                    d.tail.append(seen=3.5)
                self.assertEqual(d.flow.poll(), [])
                d.flow.close()
                self.assertFalse(d.client.requests)
                row, = d.flow.reviews[0].report()["turns"]
                self.assertIsNone(row["displayed"])
                self.assertIsNone(row["akagi"])

    def test_late_response_does_not_seed_identical_next_draw(self):
        matcher = Matcher()
        d = self.make(matcher=matcher)
        d.push(d.events[:3])
        d.client.now = 3.5
        d.tail.append(seen=3.5)
        self.assertEqual(d.flow.poll(), [])
        self.assertFalse(matcher.pending)
        self.assertEqual(d.push(d.events[3:], seen=3.5), [])
        d.client.now = 7
        self.assertEqual(d.flow.poll(), [])
        d.flow.close()
        self.assertFalse(d.client.requests)
        self.assertFalse(any(t["akagi"] for t in d.flow.reviews[0].report()["turns"]))

    def test_client_timeout_falls_back_only_before_end(self):
        d = self.make(client=MockCodex("timeout"))
        d.push(d.events[:3])
        d.tail.append()
        shown, = d.until(bool)
        self.assertEqual((shown.source, shown.elapsed_ms), ("fallback", 4500))
        self.assertEqual(shown.action.id, d.client.requests[0].akagi.action_id)
        self.assertEqual(d.flow.poll(), [])

    def test_expired_completed_request_never_shown(self):
        d = self.make()
        d.push(d.events[:3])
        d.tail.append()
        d.client.delay = 5
        d.until(lambda _: d.client.now >= 5)
        self.assertEqual(len(d.client.requests), 1)
        self.assertEqual(d.flow.poll(), [])
        self.assertIsNone(d.flow.reviews[0].report()["turns"][0]["displayed"])

    def test_batched_next_turn_invalidates_first_even_with_reference(self):
        for fmt in FORMATS:
            d = self.make(fmt)
            d.push(d.events[:3])
            d.tail.append()
            self.assertEqual(d.push(d.events[3:]), [])
            d.tail.append()
            self.assertEqual(d.until(bool)[0].decision_id, "web-1/1/9")
            self.assertEqual([r.decision_id for r in d.client.requests], ["web-1/1/9"])
            self.assertTrue(d.flow.reviews[0].report()["turns"][0]["cancelled"])

    def test_cancel_waiting_and_recover_only_at_opening(self):
        for fault in ("reset", "desync", "epoch", "rollback"):
            d = self.make()
            d.push(d.events[:3])
            if fault == "reset":
                d.tail.append()
                d.tail.rows[-1].update(kind="reset", data=dict(reason="lost"))
            elif fault == "desync":
                d.tail.append(dict(type="dahai"))
            elif fault == "epoch":
                d.tail.epoch += 1
            else:
                d.client.now = -1
            d.tail.append()
            self.assertEqual(d.flow.poll(), [])
            d.client.now = 0
            self.assertEqual(d.push(d.events[3:]), [])
            self.assertFalse(d.client.requests)
            self.assertTrue(d.flow.reviews[0].report()["turns"][0]["cancelled"])
            d.push(d.events[:3])
            d.tail.append()
            self.assertEqual(d.until(bool)[0].decision_id, "web-2/1/1")

    def test_cancel_client_on_close_or_match_replacement(self):
        for close in (False, True):
            client = Blocked()
            d = self.make(client=client)
            d.push(d.events[:3])
            d.tail.append()
            d.until(lambda _: client.entered.is_set())
            if not close:
                self.assertEqual(d.push(d.events[:2]), [])
            d.flow.close()
            d.flow.close()
            self.assertTrue(client.exited.is_set())
            self.assertEqual(d.tail.closed, 1)
            self.assertEqual(d.flow.poll(), [])
            row, = d.flow.reviews[0].report()["turns"]
            self.assertTrue(row["cancelled"])
            self.assertIsNone(row["displayed"])

    def test_history_expiry_and_partial_state(self):
        for case in ("history", "expired", "snapshot", "legal", "mismatch", "prefix"):
            class Partial(Tracker):
                def feed(self, row):
                    state = super().feed(row)
                    if state["snapshot"]:
                        if case == "mismatch":
                            legal = state["legal"]
                            state["legal"] = replace(legal, actions=legal.actions[:-1])
                        elif case in state:
                            state[case] = None
                    return state

            d = self.make(tracker=Partial)
            if case == "expired":
                d.client.now = 5
            self.assertEqual(d.push(d.events[:3], live=case != "history"), [])
            d.tail.append(seen=d.client.now)
            self.assertEqual(d.flow.poll(), [])
            d.flow.close()
            self.assertFalse(d.client.requests)
            self.assertTrue(all(t["displayed"] is None
                                for t in d.flow.reviews[0].report()["turns"]))

    def test_wrong_reference_and_historical_response(self):
        class Wrong(Matcher):
            def feed(self, row, *, turn, now):
                if turn:
                    return Reference(dict(decision_id="old/1/1", action_id="a", ranked=["a"]))

        for matcher in (Wrong(), Matcher()):
            d = self.make(matcher=matcher)
            d.push(d.events[:2], live=False)
            d.tail.append(live=False)
            d.push([d.events[2]])
            d.client.now = 3.5
            self.assertEqual(d.flow.poll(), [])
            d.flow.close()
            self.assertFalse(d.client.requests)

    def test_invalid_format(self):
        with self.assertRaises(ValueError):
            Example("unknown")
