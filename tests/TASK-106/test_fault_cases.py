"""Offline reference-level replay. No Flow, files, threads or inference."""
import json
import unittest
from dataclasses import asdict, replace

from src.web.guard import Guard
from src.web.match import Matcher
from src.web.state import Tracker

from fault_cases import FIRST, FORMATS, SECOND, library


class Replay:
    def __init__(self, fmt):
        self.fmt = fmt
        self.guard = Guard()
        self.matcher = Matcher()
        self.game = 0
        self.tracker = self.turn = None

    def feed(self, step):
        row, now = step.row, step.now
        gate = self.guard.feed(row, now=now)
        if gate["op"] == "reset":
            self.matcher.reset()
            self.tracker = self.turn = None
        if gate["op"] != "apply":
            return gate, None
        if row["kind"] == "mjai_event":
            if row["data"]["event"]["type"] == "start_game":
                self.game += 1
                self.tracker = Tracker(f"web-{self.game}", self.fmt)
                self.matcher.reset()
            if self.turn is not None:
                self.matcher.cancel()
                self.turn = None
            state = self.tracker.feed(row)
            if gate["allow"] and state["legal"] and state["legal"].complete:
                if state["snapshot"].state.match_format != self.fmt:
                    raise ValueError("format mismatch")
                self.turn = dict(state, deadline=row["seen"] + 5)
        ref = self.matcher.feed(row, turn=self.turn if gate["allow"] else None, now=now)
        if row["kind"] == "bot_reaction" and not gate["allow"]:
            self.matcher.cancel()
        return gate, ref.to_dict() if ref is not None else None


def expected(step):
    reason = step.reason
    if reason in {"gap", "source_reset"}:
        op = "reset"
    elif reason in {"duplicate", "old_seq", "old_epoch", "unsynced"}:
        op = "drop"
    else:
        op = "apply"
    # Fixed legal tsumogiri for this hand, pinned to the baseline action order.
    ref = dict(decision_id=step.show, action_id="a12", ranked=["a12"]) if step.show else None
    return dict(op=op, reason=reason, allow=reason == "live"), ref


def replay(case):
    stream = Replay(case.fmt)
    trace = []
    for n, step in enumerate(case.steps, 1):
        want = expected(step)
        try:
            actual = stream.feed(step)
        except Exception as exc:
            actual = type(exc).__name__
        if actual != want:
            raise AssertionError(json.dumps(dict(
                case=case.name, fmt=case.fmt, arrival=n, expected=want, actual=actual,
                prefix=[asdict(item) for item in case.steps[:n]],
            ), sort_keys=True))
        trace.append(actual)
    return trace


class FaultCases(unittest.TestCase):
    def test_catalog(self):
        for fmt in FORMATS:
            cases = list(library(fmt))
            self.assertEqual(len(cases), 13)
            self.assertEqual(len({case.name for case in cases}), len(cases))
            for case in cases:
                self.assertTrue(case.triggers)
                self.assertTrue(all(1 <= i < case.recovery for i in case.triggers))
                self.assertIsNotNone(case.steps[case.recovery - 1].show)
                self.assertEqual(case.fmt, fmt)

    def test_replay_and_determinism(self):
        for fmt in FORMATS:
            for case, copy in zip(library(fmt), library(fmt), strict=True):
                with self.subTest(fmt=fmt, name=case.name):
                    self.assertEqual(case, copy)
                    trace = replay(case)
                    self.assertEqual(trace, replay(copy))
                    ids = [ref["decision_id"] for _, ref in trace if ref]
                    self.assertEqual(len(ids), len(set(ids)))

    def test_shortest_prefix(self):
        for fmt in FORMATS:
            case = next(library(fmt))
            index = case.recovery - 2
            self.assertEqual(case.steps[index + 1].show, SECOND)
            # Wrongly expect the stale reply to re-display the first decision.
            steps = (*case.steps[:index], replace(case.steps[index], show=FIRST),
                     *case.steps[index + 1:])
            bad = replace(case, steps=steps)
            replay(replace(bad, steps=steps[:index]))
            with self.assertRaises(AssertionError) as failure:
                replay(bad)
            evidence = json.loads(str(failure.exception))
            self.assertEqual(evidence["arrival"], index + 1)
            self.assertEqual(evidence["prefix"], [asdict(s) for s in steps[:index + 1]])
            self.assertIsNone(evidence["actual"][1])


if __name__ == "__main__":
    unittest.main()
