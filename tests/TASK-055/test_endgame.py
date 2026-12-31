"""Offline comparison against the frozen TASK-053 mock, without changing it."""
import json
import unittest
from dataclasses import replace
from pathlib import Path

from benchmarks.quality import __main__ as bench
from benchmarks.quality.cases import cases
from src.decision.endgame import compare
from src.domain import Action, Request, State
from src.mahjong.actions import PassedWin
from src.mahjong.scoring import Events

CASES = {c.decision_id.split("/")[0]: c for c in cases()}
ROOM = bench.ROOM


def analyze(name="east_only-indirect", goal="争一", rules=ROOM, scoring=Events(), **changes):
    case = CASES[name]
    state = State(dict(case.state, **changes))
    actions = bench.legal_actions(State(case.state), case.payer)
    return compare(state, actions, rules, goal, scoring=scoring)


class Endgame(unittest.TestCase):
    def test_frozen_baseline_and_v1(self):
        frozen = json.loads(Path("reports/TASK-053/baseline.json").read_text(encoding="utf8"))
        checked = 0
        for row in frozen["rows"]:
            name = row["id"].split("/")[0]
            if not name.endswith(("-indirect", "-narrow", "-direct")):
                continue
            with self.subTest(name=name):
                case = CASES[name]
                actual = bench.evaluate(case)
                for key in ("move", "goal", "input", "actions", "delivered"):
                    self.assertEqual(actual[key], row[key])
                self.assertEqual(row["goal"], name.endswith("-direct"))
                state = State(case.state)
                actions = bench.legal_actions(state, case.payer)
                result = compare(state, actions, ROOM, "争一", scoring=Events())
                first = actions[0].id
                request = Request(dict(schema_version=1, decision_id=row["id"], mode="deep",
                                       state=case.state, actions=row["actions"], facts=result.v1_facts(),
                                       akagi=dict(decision_id=row["id"], action_id=first,
                                                  ranked=[first])))
                request.validate_complete(actions)
                self.assertEqual(request, Request.from_json(request.to_json()))
                self.assertEqual(set(result.strategy), {a.id for a in actions})
                if case.payer is None:
                    self.assertEqual(row["move"], "riichi:9m")
                    self.assertIn("现物防守", result.strategy["a10"])
                    self.assertIn("同分或落后", result.strategy["a13"])
                else:
                    p = result.ron
                    self.assertEqual([p.before, p.after, p.transition.action,
                                      list(p.transition.scores)], row["expected_projection"])
                    self.assertEqual(row["move"], "ron")
                    self.assertEqual("可考虑" in result.strategy["a1"], case.payer == 2)
                checked += 1
        self.assertEqual(checked, 6)

    def test_risk_and_deposit(self):
        r = analyze("hanchan-narrow")
        self.assertIn("默听暂计31000", r.facts["endgame.standing.a12"].text)
        self.assertIn("荣和仍需有役", r.strategy["a12"])
        self.assertNotIn("默听", r.facts["endgame.standing.a10"].text)
        self.assertIn("30000点，按同分顺序第1", r.facts["endgame.standing.a13"].text)
        self.assertEqual(r.facts["endgame.river.1.a10"].actor, 1)
        self.assertNotIn("endgame.risk.1.a10", r.facts)
        self.assertNotIn("endgame.loss.1.a10", r.facts)
        self.assertIn("放弃本巡听牌", r.strategy["a10"])
        self.assertEqual(r.facts["endgame.loss.1.a12"].text,
                         r.facts["endgame.loss.1.a13"].text)
        self.assertIn("第2，终局", r.facts["endgame.loss.1.a13"].text)
        self.assertEqual(r.facts["endgame.loss.1.a13"].precision, "estimate")
        for a in ("a12", "a13"):
            f = r.facts["endgame.risk.1." + a]
            self.assertEqual((f.precision, f.action_id), ("estimate", a))
        reverse = replace(ROOM, tie_order=(1, 0, 2, 3))
        r = analyze("hanchan-narrow", rules=reverse)
        self.assertIn("同分顺序第2", r.facts["endgame.standing.a13"].text)
        self.assertNotIn("同分或落后", analyze("hanchan-narrow", "保二").strategy["a13"])

    def test_actual_and_counterfactual(self):
        for name, actual, hypothetical in (("direct", 1, 2), ("indirect", 2, 1)):
            r = analyze("east_only-" + name)
            self.assertEqual(r.ron.after, actual)
            self.assertEqual(r.facts["endgame.win.a0"].precision, "exact")
            h = r.facts["endgame.hypothesis.a0"]
            self.assertEqual(h.precision, "estimate")
            self.assertIn(f"→第{hypothetical}", h.text)

    def test_goal_tradeoffs(self):
        for goal in ("保二", "避四"):
            self.assertIn("兑现", analyze(goal=goal).strategy["a0"])
        scores = [21000, 34000, 26000, 19000]
        self.assertIn("未达目标", analyze(goal="保二", scores=scores).strategy["a0"])
        self.assertIn("兑现", analyze(goal="避四", scores=scores).strategy["a0"])
        self.assertIn("可能失位", analyze().strategy["a1"])
        self.assertNotIn("可考虑", analyze(remaining=0, scoring=Events(last=True)).strategy["a1"])

    def test_calendar(self):
        for case, boundary in (("hanchan-east4", "advance"), ("hanchan-extra", "extend"),
                               ("east_only-extra", "extend"), ("hanchan-direct", "end")):
            r = analyze(case)
            self.assertEqual(r.ron.transition.action, boundary)
            self.assertEqual("兑现" in r.strategy["a0"], boundary == "end")
        r = analyze(dealer=0, rules=replace(ROOM, win_stop=False))
        self.assertEqual(r.ron.transition.action, "repeat")
        self.assertEqual(r.ron.transition.next_hand.honba, 1)
        self.assertEqual(analyze(round_wind="S", round_number=1).ron.transition.action, "end")

    def test_tied_settlement_and_pot(self):
        scores = [29200, 30500, 21700, 18600]
        self.assertEqual(analyze(scores=scores).ron.after, 1)
        self.assertEqual(analyze(scores=scores, rules=replace(
            ROOM, tie_order=(1, 0, 2, 3))).ron.after, 2)
        p = analyze(honba=1, sticks=1, scores=[29200, 31200, 20000, 18600]).ron
        self.assertEqual(p.transition.scores, (31800, 31200, 18400, 18600))

    def test_furiten(self):
        self.assertIs(analyze().passed, PassedWin.TEMPORARY)
        r = analyze(riichi=[True, False, False, False])
        self.assertIs(r.passed, PassedWin.RIICHI)
        self.assertIsNone(r.ron)  # no ura
        self.assertIn("本局结束", r.facts["endgame.furiten.a1"].text)
        self.assertEqual(r.facts["endgame.future.a1"].precision, "estimate")
        self.assertIs(analyze(riichi=None).passed, PassedWin.UNKNOWN)
        state = State(CASES["east_only-indirect"].state)
        only_pass = [Action(dict(kind="pass", id="x"))]
        self.assertIsNone(compare(state, only_pass, ROOM, "保二").passed)

    def test_missing_and_duplicate(self):
        for changes in (dict(scoring=None), dict(rules=None), dict(match_format="unknown"),
                        dict(scores=[None, 31200, 21000, 18600]), dict(sticks=None)):
            r = analyze(**changes)
            self.assertIsNone(r.ron)
            self.assertNotIn("endgame.win.a0", r.facts)
            self.assertNotIn("可考虑", r.strategy["a1"])
        state = State(CASES["east_only-indirect"].state)
        actions = bench.legal_actions(state, 2)
        with self.assertRaises(ValueError):
            compare(state, actions * 2, ROOM, "争一")
        with self.assertRaises(ValueError):
            compare(state, actions, ROOM, "unknown")
