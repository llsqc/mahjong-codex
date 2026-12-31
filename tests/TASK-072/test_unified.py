import unittest
from dataclasses import replace
from threading import Event
from time import monotonic
from unittest.mock import Mock

from src.decision.pipeline import FORMATS, ROOM, MockCodex
from src.decision.unified import Session, Snapshot
from src.decision.unified.adapters import desktop_event, manual_turn
from src.domain import Reference, State
from src.mahjong.actions import ActionRules, PassedWin, Window
from src.mahjong.scoring import Events
from src.manual.turns import example, prepare
from src.replay import Replay
from src.replay.simulation.offline import QueueExecutor


def reference(prefix, legal, *, deadline, cancel):
    key = legal.require_complete()[0].id
    return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))


def fixture(fmt):
    doc = example(fmt)
    doc["rows"][0].update(kyoku=4, scores=[29200, 31200, 21000, 18600])
    return doc


def submit(app, doc, desktop, deadline):
    if desktop:
        # State is a shared fixture. Feed individual public events independently.
        _, state, legal = prepare(doc)
        events = list(Replay(app.match_id, 0, doc["match_format"]).play(doc["rows"]))
        for prefix in events[:-1]:
            if app.cursor is None or prefix.source_seq > app.cursor.source_seq:
                desktop_event(app, prefix)
        snap = Snapshot(events[-1], state, Window("draw", frozenset()),
                        ActionRules("manual", "strict", "off"), PassedWin.CLEAR,
                        Events(), ROOM, "争一")
        run = desktop_event(app, events[-1], snapshot=snap, started=0, deadline=deadline)
    else:
        snap, legal = manual_turn(app, doc, match_rules=ROOM, goal="争一")
        run = app.submit(snap, started=0, deadline=deadline)
    assert run.ticket.legal == legal
    return run


class Unified(unittest.TestCase):
    def exercise(self, fmt, case, desktop):
        doc = fixture(fmt)
        client, queue = MockCodex(case), QueueExecutor()
        provider = Mock(side_effect=None if case == "missing" else reference, return_value=None)
        limit = {"expired": 0, "short": 2}.get(case, 6)
        with Session("fixture", provider, client, executor=queue, clock=lambda: client.now) as app:
            if case == "cancel":
                client.interrupt = app.cancel
            run = submit(app, doc, desktop, limit)
            self.assertIs(submit(app, doc, desktop, 9), run)
            t = run.ticket
            self.assertEqual(t.end, min(5, limit))
            self.assertEqual(t.decision_id, "fixture/1/9")
            self.assertEqual(run.local.memory.decision_id, t.decision_id)
            queue.drain()
            first = app.poll(run)
            queue.drain()
            shown = first or app.poll(run)
            self.assertIsNone(app.poll(run))
            self.assertEqual(provider.call_count, int(case != "expired"))
            self.assertEqual(len(client.requests), int(case not in ("expired", "missing")))
            expected = dict(normal=None, cancel="cancelled", timeout="timeout",
                            missing="missing_reference", short="short_time", expired="timeout")
            self.assertEqual(t.result.fallback_reason, expected[case])
            if case in ("timeout", "short"):
                self.assertEqual(shown.action, t.reference)
                self.assertEqual(shown.source, "fallback")
            elif case == "normal":
                self.assertTrue(t.strategy)
                self.assertTrue(any(k.startswith("endgame.") for k in t.request.facts))
                self.assertEqual(shown.reason, t.request.facts["ukeire." + shown.action.id].text)
            else:
                self.assertFalse(shown and shown.action)
            if shown and shown.action:
                app.played(t.decision_id, t.legal.actions[-1])
        self.assertTrue(t.stop.is_set())
        self.assertFalse(queue.jobs)
        self.assertEqual(app.observation_errors, 0)
        report = app.review.report()
        row, = report["turns"]
        if case in ("cancel", "timeout", "short"):
            self.assertTrue(row["late"])
        if case == "normal":
            self.assertTrue(row["corrected"])
            self.assertTrue(row["player_changed"])
        return (t.decision_id, t.legal, t.request, t.answer, shown, t.result, report)

    def test_equivalence(self):
        for fmt in FORMATS:
            for case in ("normal", "missing", "timeout", "cancel", "expired", "short"):
                with self.subTest(fmt=fmt, case=case):
                    self.assertEqual(self.exercise(fmt, case, False), self.exercise(fmt, case, True))

    def test_desktop_pass_is_verified(self):
        doc = fixture("east_only")
        doc["rows"][-2]["pai"] = "P"
        _, draw, _ = prepare(doc)
        data = draw.to_dict()
        data["hand"].pop()
        data.update(draw=None, remaining=draw.remaining + 1)
        queue, client = QueueExecutor(), MockCodex("normal")

        def choose_pass(prefix, legal, **options):
            key = next(a.id for a in legal.require_complete() if a.kind == "pass")
            return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))

        with Session("m", choose_pass, client, executor=queue, clock=lambda: client.now) as app:
            for prefix in Replay("m", 0, "east_only").play(doc["rows"][:-1]):
                desktop_event(app, prefix)
            snap = Snapshot(prefix, State(data), Window("discard", frozenset({"pon", "pass"}),
                            3, "5z"), ActionRules("manual", "strict", "off"),
                            PassedWin.CLEAR, Events())
            run = desktop_event(app, prefix, snapshot=snap, started=0, deadline=6)
            queue.drain()
            self.assertIsNone(app.poll(run))
            queue.drain()
            result = app.poll(run)
            self.assertEqual((result.source, result.action.kind), ("cloud", "pass"))
            self.assertEqual(run.ticket.answer.fact_ids, ("special." + result.action.id,))
            self.assertTrue(app.review.report()["turns"][0]["corrected"])

    def test_conflicts_and_tightening(self):
        queue = QueueExecutor()
        with Session("m", reference, MockCodex("normal"), executor=queue, clock=lambda: 0) as app:
            snap, _ = manual_turn(app, fixture("east_only"))
            p = snap.prefix
            other = State(dict(snap.state.to_dict(), match_format="hanchan"))
            for bad in (replace(snap, state=other), replace(snap, window=Window("discard", None)),
                        replace(snap, prefix=replace(p, events=p.events[-1:])),
                        replace(snap, prefix=replace(p, ended=True))):
                with self.assertRaises(ValueError):
                    app.submit(bad, started=0, deadline=6)
            with self.assertRaises(ValueError):
                desktop_event(app, p, snapshot=replace(snap, prefix=replace(p, source_seq=10)),
                              started=0, deadline=6)
            self.assertFalse(queue.jobs)
            run = app.submit(snap, started=0, deadline=6)
            with self.assertRaises(ValueError):
                app.submit(replace(snap, goal="争一"), started=0, deadline=6)
            self.assertIs(app.submit(snap, started=0, deadline=4), run)
            self.assertEqual((run.ticket.cutoff, run.ticket.end), (2.5, 4))
        queue.drain()
        self.assertTrue(run.ticket.stop.is_set())
        self.assertIsNone(app.poll(run))
        with self.assertRaises(RuntimeError):
            app.update(p)

    def test_next_turn_retires_pending_and_rejects_rollback(self):
        queue, client = QueueExecutor(), MockCodex("normal")
        doc = fixture("east_only")
        with Session("m", reference, client, executor=queue, clock=lambda: 0) as app:
            first, _ = manual_turn(app, dict(doc, rows=doc["rows"][:2]))
            run = app.submit(first, started=0, deadline=6)
            queue.drain()
            self.assertIsNone(app.poll(run))
            second, _ = manual_turn(app, doc)
            new = app.submit(second, started=0, deadline=6)
            with self.assertRaises(ValueError):
                app.submit(first, started=0, deadline=6)
            queue.drain()
            self.assertIsNone(app.poll(run))
            self.assertIsNone(app.poll(new))
            queue.drain()
            self.assertEqual(app.poll(new).decision_id, "m/1/9")
            self.assertEqual([r.decision_id for r in client.requests], ["m/1/9"])
            self.assertTrue(app.review.report()["turns"][0]["cancelled"])

    def test_close_signals_and_joins_owned_workers(self):
        entered, exited = Event(), Event()

        def blocking(prefix, legal, *, deadline, cancel):
            entered.set()
            if cancel.wait(3):
                exited.set()

        client = MockCodex("normal")
        with Session("m", blocking, client) as app:
            snap, _ = manual_turn(app, fixture("hanchan"))
            now = monotonic()
            run = app.submit(snap, started=now, deadline=now + 6)
            self.assertTrue(entered.wait(2))
        self.assertTrue(exited.is_set())
        self.assertTrue(run.ticket.ref_job.done() and run.ticket.facts.done())
        self.assertFalse(client.requests)
        self.assertTrue(app.review.report()["turns"][0]["cancelled"])
