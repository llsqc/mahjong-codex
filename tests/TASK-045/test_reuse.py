import unittest
from dataclasses import replace
from time import perf_counter_ns
from unittest.mock import patch

from benchmarks.offline.latency import RULES, Inline, Inference, scenario, window
from src.decision import facts, offline
from src.domain import Event, Reference, State
from src.replay import Marker
from src.mahjong.actions import PassedWin, Window
from src.mahjong.scoring import Events


def reference(prefix, legal, **kwargs):
    key = legal.require_complete()[0].id
    return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))


def setup(case, prepared, delay=0):
    prefix, before, state = case
    client = Inference(delay)
    app = offline.Offline(prefix.match_id, reference, client, Inline(), clock=lambda: client.now)
    app.update(replace(prefix, events=(), source_seq=0))
    for i in range(1, len(prefix.events)):
        app.update(replace(prefix, events=prefix.events[:i], source_seq=i))
    if prepared and not app.prepare(before, RULES).result(60):
        raise AssertionError("preparation cancelled")
    app.update(prefix)
    return app


def start(app, state, buttons=None, **kwargs):
    return app.start(state, buttons or window(state), RULES, started=0, deadline=6,
                     passed=PassedWin.CLEAR, **kwargs)


class Reuse(unittest.TestCase):
    def open(self, case, prepared=True, delay=0):
        app = setup(case, prepared, delay)
        self.addCleanup(app.close)
        return app

    def check_run(self, app, state, hit, **kwargs):
        with (patch.object(facts, "for_discards", wraps=facts.for_discards) as ukeire,
              patch.object(facts, "defense_facts", wraps=facts.defense_facts) as defense,
              patch.object(offline, "_full", wraps=offline._full) as full):
            run = start(app, state, **kwargs)
            self.assertEqual(run.local.cache_hit, hit)
            self.assertIs(run, start(app, state, **kwargs))
            self.assertEqual(app.poll(run).source, "cloud")
            self.assertEqual((ukeire.call_count, defense.call_count, full.call_count),
                             (0, 0, 0) if hit else (1, 1, 1))
            return run.ticket.request

    def test_hit_and_unprepared_full_request(self):
        case = scenario(6)
        baseline = self.check_run(self.open(case, False), case[2], False)
        self.assertTrue(any(a.kind == "riichi" for a in baseline.actions))
        self.assertEqual(self.check_run(self.open(case), case[2], True), baseline)

    def test_defense_with_river_and_missing_history(self):
        prefix, before, state = scenario(0)
        rivers = [[], [], [], ["9m"]]
        before = State(dict(before.to_dict(), discards=rivers))
        state = State(dict(state.to_dict(), discards=rivers))
        missing = self.open((prefix, before, state))
        run = start(missing, state)
        self.assertFalse(run.local.cache_hit)
        with self.assertRaisesRegex(ValueError, "river_mismatch"):
            run.ticket.facts.result()
        self.assertEqual(missing.poll(run).source, "fallback")
        self.assertIsNone(run.ticket.request)

        draw = prefix.events[0].to_dict()
        discard = Event(dict(draw, actor=3, kind="discard",
                             payload=dict(tile="9m", tsumogiri=True)))
        prefix = replace(prefix, source_seq=2, events=(discard, Event(dict(draw, seq=1))))
        case = prefix, before, state
        baseline = self.check_run(self.open(case, False), state, False)
        req = self.check_run(self.open(case), state, True)
        self.assertEqual(req, baseline)
        self.assertTrue(any("现物（该家曾舍同种牌）" in v.text for v in req.facts.values()))

    def test_invalid_entry_falls_back(self):
        case = scenario(0)
        state = case[2]
        baseline = self.check_run(self.open(case, False), state, False)
        for kind in ("version", "state", "actions", "miss"):
            with self.subTest(kind=kind):
                app = self.open(case)
                cache = app._cache
                entry = cache.lookup(app._version, state, window(state))
                legal = entry.result
                bad = dict(version=replace(entry, version=entry.version-1),
                           state=replace(entry, state=State(dict(state.to_dict(), remaining=68))),
                           actions=replace(entry, result=replace(legal, actions=legal.actions[:-1])),
                           miss=None)[kind]
                with patch.object(cache, "lookup", return_value=bad):
                    self.assertEqual(self.check_run(app, state, False), baseline)

    def test_cancel_and_next_hand(self):
        case = scenario(0)
        prefix, _, state = case
        app = self.open(case)
        run = start(app, state)
        self.assertTrue(run.local.cache_hit)
        app.cancel()
        self.assertIsNone(run.ticket.request)
        self.assertIsNone(app.poll(run))
        app.update(replace(prefix, source_seq=2, ended=True, markers=(Marker(1, 'end_kyoku'),)))
        app.update(replace(prefix, hand_id="2", source_seq=3, events=()))
        event = prefix.events[0]
        new = Event(dict(event.to_dict(), hand_id="2"))
        app.update(replace(prefix, hand_id="2", source_seq=4, events=(new,)))
        req = self.check_run(app, state, False)
        self.assertNotEqual(req.decision_id, run.ticket.decision_id)
        self.assertIsNone(app.poll(run))

    def test_cutoff_and_expiry(self):
        case = scenario(0)
        for delay, expected in ((4500, "fallback"), (5000, "none")):
            app = self.open(case, delay=delay)
            run = start(app, case[2])
            self.assertTrue(run.local.cache_hit)
            self.assertEqual((run.ticket.cutoff, run.ticket.end), (4.5, 5))
            self.assertEqual(app.poll(run).source, expected)

    def test_current_scoring_events(self):
        prefix, before, state = scenario(8)

        def winning(s):
            data = s.to_dict()
            data["hand"][data["hand"].index("7m")] = "6m"
            return State(data)

        state = winning(state)
        case = replace(prefix, opening=winning(prefix.opening)), winning(before), state
        scores = []
        for events in (Events(), Events(first_draw=True)):
            options = dict(buttons=Window("draw", frozenset({"riichi", "tsumo"})),
                           eligible=lambda *args: True, scoring_events=events)
            baseline = self.check_run(self.open(case, False), state, False, **options)
            with patch.object(facts, "score", wraps=facts.score) as score:
                req = self.check_run(self.open(case), state, True, **options)
                score.assert_called_once()
                self.assertIs(score.call_args.args[-1], events)
            self.assertEqual(req, baseline)
            scores.append(next(v.text for k, v in req.facts.items() if k.startswith("score.")))
        self.assertNotEqual(*scores)


def benchmark():
    from statistics import median

    pairs = []
    for i in range(20):
        case = scenario(i)
        requests, times = {}, {}
        for hit in (False, True) if i < 10 else (True, False):
            app = setup(case, hit)
            try:
                begin = perf_counter_ns()
                run = start(app, case[2])
                decision = app.poll(run)
                times[hit] = (perf_counter_ns() - begin) / 1e6
                if run.local.cache_hit != hit or decision.source != "cloud":
                    raise AssertionError("unexpected path")
                requests[hit] = run.ticket.request
            finally:
                app.close()
        if requests[False] != requests[True]:
            raise AssertionError("request mismatch")
        pairs.append((times[False], times[True]))
        print(i, *(round(t, 3) for t in pairs[-1]))
    print("medians (full, hit, paired savings) ms",
          *(round(median(col), 3) for col in zip(*pairs)),
          round(median(a-b for a, b in pairs), 3))


if __name__ == "__main__":
    benchmark()
