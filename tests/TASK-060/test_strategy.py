"""Synthetic v1 requests only. No live adapters."""
import unittest
from concurrent.futures import ThreadPoolExecutor
from dataclasses import replace
from threading import Event

from benchmarks.offline.latency import Inline, RULES as DRAW_RULES, SyntheticScheduler, scenario, window
from benchmarks.quality.__main__ import ROOM, RULES, legal_actions
from benchmarks.quality.cases import cases
from src.codex_client.client import Outcome
from src.decision.endgame import compare
from src.decision.offline import Offline
from src.decision.verify import verify
from src.domain import Answer, Reference, Request, State
from src.mahjong.actions import PassedWin, Window, enumerate_actions
from src.mahjong.scoring import Events, has_yaku
from src.replay import Prefix

CASES = {c.decision_id.split("/")[0]: c for c in cases()}


def reference(prefix, legal, **kwargs):
    first = legal.require_complete()[0].id
    return Reference(dict(decision_id=prefix.decision_id, action_id=first, ranked=[first]))


class Client:
    def __init__(self, choice=None, citation=None):
        self.requests = []
        self.choice = choice
        self.citation = citation

    def decide(self, request, legal, **kwargs):
        self.requests.append(request)
        key = self.choice or request.akagi.action_id
        answer = Answer(dict(decision_id=request.decision_id, action_id=key,
                             fact_ids=[self.citation] if self.citation else [],
                             reason="假设一定成立"))
        return Outcome(request.decision_id, "ok", "ok", answer)


class Strategy(unittest.TestCase):
    def controller(self, prefix, client):
        app = Offline(prefix.match_id, reference, client, Inline(), verify=verify, clock=lambda: 0)
        self.addCleanup(app.close)
        app.update(prefix)
        return app

    def exercise(self, name, *, goal="争一", rules=ROOM, scoring=Events(), client=None, **changes):
        case = CASES[name]
        state = State(dict(case.state, **changes))
        client = client or Client()
        app = self.controller(Prefix(name, "h", 0, state), client)
        buttons = (Window("draw", frozenset({"riichi"})) if case.payer is None else
                   Window("discard", frozenset({"ron", "pass"}), case.payer, "8s"))
        options = dict(started=0, passed=PassedWin.CLEAR, eligible=lambda s, w, a: has_yaku(s, a),
                       match_rules=rules, scoring_events=scoring, goal=goal)
        run = app.start(state, buttons, RULES, **options)
        self.assertIs(run, app.start(state, buttons, RULES, **options))
        with self.assertRaisesRegex(ValueError, "conflicting_snapshot"):
            app.start(state, buttons, RULES, **dict(options, goal="避四"))
        decision = app.poll(run)
        self.assertIsNone(app.poll(run))
        self.assertEqual(len(client.requests), 1)
        req = client.requests[0]
        self.assertEqual(req, Request.from_json(req.to_json()))
        self.assertEqual(req.decision_id, decision.decision_id)
        req.validate_complete(legal_actions(state, case.payer))
        for note in run.ticket.strategy.values():
            self.assertNotIn(note, req.to_json())
        return req, run.ticket, decision

    def test_calendar_and_payer(self):
        for name in ("east_only-direct", "east_only-indirect", "hanchan-direct",
                     "hanchan-indirect", "hanchan-east4"):
            with self.subTest(name=name):
                req, ticket, decision = self.exercise(name)
                actual = req.facts["endgame.win.a0"]
                other = req.facts["endgame.hypothesis.a0"]
                self.assertEqual((actual.precision, other.precision), ("exact", "estimate"))
                self.assertIn("进局" if name.endswith("east4") else "终局", actual.text)
                direct = CASES[name].payer == 1
                self.assertIn("座位1直击" if direct else "非直击", actual.text)
                self.assertIn("→第1" if direct else "→第2", actual.text)
                # East 4 in hanchan trails by only 1000, either payer suffices.
                self.assertIn("→第2" if name.endswith("-direct") else "→第1", other.text)
                self.assertEqual(decision.action.kind, "ron")
                self.assertIn("争一", ticket.strategy["a1"])
                self.assertIn("special.a1", req.facts)
                self.assertIn("score.a0", req.facts)

    def test_deposit_and_tie_priority(self):
        for order, place in (((0, 1, 2, 3), 1), ((1, 0, 2, 3), 2)):
            req, ticket, _ = self.exercise("hanchan-narrow", rules=replace(ROOM, tie_order=order))
            self.assertIn(f"30000点，按同分顺序第{place}", req.facts["endgame.standing.a13"].text)
            self.assertIn("现物防守", ticket.strategy["a10"])
            self.assertEqual(req.facts["endgame.river.1.a10"].actor, 1)
            self.assertEqual(req.facts["endgame.loss.1.a13"].precision, "estimate")
            self.assertIn("ukeire.a13", req.facts)

    def test_verifier_and_final_action(self):
        for choice, citation, kept in (("a1", "endgame.future.a1", "special.a1"),
                                       ("a0", "endgame.win.a0", "score.a0"),
                                       ("a0", "endgame.hypothesis.a0", "score.a0")):
            req, ticket, d = self.exercise("east_only-direct", client=Client(choice, citation))
            self.assertEqual((d.source, d.action.id), ("cloud", choice))
            self.assertEqual(ticket.answer.fact_ids, (kept,))
            self.assertEqual(d.reason, req.facts[kept].text)
        _, ticket, d = self.exercise("east_only-direct", client=Client("bogus"))
        self.assertEqual((d.source, d.fallback_reason), ("fallback", "invalid"))
        self.assertIsNone(ticket.answer)

    def test_missing_context(self):
        for changes in (dict(goal=None), dict(goal="未知"), dict(rules=None),
                        dict(rules=replace(ROOM, tie_order=None)), dict(match_format="unknown"),
                        dict(scores=[None, 31200, 21000, 18600])):
            req, ticket, d = self.exercise("east_only-direct", **changes)
            self.assertFalse(ticket.strategy)
            self.assertFalse(any(k.startswith("endgame.") for k in req.facts))
            self.assertEqual(d.source, "cloud")
        req, ticket, d = self.exercise("east_only-direct", scoring=None)
        self.assertNotIn("endgame.win.a0", req.facts)
        self.assertEqual(req.facts["endgame.unknown.a0"].precision, "estimate")
        self.assertIn("无法确认", ticket.strategy["a0"])
        self.assertEqual(d.source, "fallback")

    def test_cache_and_cancel(self):
        prefix, before, state = scenario(6)
        prefix = replace(prefix, opening=State(dict(prefix.opening.to_dict(), round_number=4)))
        before, state = (State(dict(s.to_dict(), round_number=4)) for s in (before, state))
        for prepared, cancel in ((False, False), (True, False), (True, True)):
            client = Client()
            app = self.controller(replace(prefix, events=(), source_seq=0), client)
            if prepared:
                self.assertTrue(app.prepare(before, DRAW_RULES).result(60))
            app.update(prefix)
            run = app.start(state, window(state), DRAW_RULES, started=0, passed=PassedWin.CLEAR,
                            match_rules=ROOM, goal="保二")
            self.assertEqual(run.local.cache_hit, prepared)
            if cancel:
                app.cancel()
                self.assertIsNone(app.poll(run))
                self.assertFalse(client.requests)
                continue
            self.assertEqual(app.poll(run).source, "cloud")
            req, = client.requests
            expected = compare(state, req.actions, ROOM, "保二", events=prefix.events)
            self.assertTrue(expected.facts)
            self.assertEqual(run.ticket.strategy, expected.strategy)
            self.assertEqual({k: f for k, f in req.facts.items() if k.startswith("endgame.")},
                             expected.facts)
            if prepared:
                self.assertEqual(req, cold)
            else:
                cold = req

    def test_cancel_in_flight(self):
        entered, release = Event(), Event()

        class Delayed(Client):
            def decide(self, request, legal, **kwargs):
                response = super().decide(request, legal, **kwargs)
                entered.set()
                release.wait(5)
                return response

        client = Delayed()
        case = CASES["east_only-direct"]
        state = State(case.state)
        prefix = Prefix("mock", "h", 0, state)
        buttons = Window("discard", frozenset({"ron", "pass"}), case.payer, "8s")
        legal = enumerate_actions(state, buttons, RULES, passed=PassedWin.CLEAR,
                                  eligible=lambda s, w, a: has_yaku(s, a))
        with ThreadPoolExecutor(2) as workers:
            scheduler = SyntheticScheduler(client, workers, verify=verify, clock=lambda: 0)
            t = scheduler.start(prefix, state, legal, started=0, goal="争一",
                                match_rules=ROOM, scoring_events=Events())
            t.ref_job.result(5)
            self.assertIsNone(scheduler.poll(t))
            try:
                self.assertTrue(entered.wait(5))
                self.assertIn("endgame.win.a0", t.request.facts)
                scheduler.cancel(t)
            finally:
                release.set()
            t.cloud.result(5)
            self.assertEqual(t.late, 1)
            self.assertEqual(scheduler.poll(t).fallback_reason, "cancelled")
            self.assertIsNone(t.result.action)
            self.assertIsNone(scheduler.poll(t))
            self.assertEqual(len(client.requests), 1)
