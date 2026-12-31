from dataclasses import asdict, replace
import unittest

from src.domain import Event
from src.replay import Replay
from src.state.memory import StrategyMemory


HAND = "1m 2m 3m 4p 5p 6p 2s 3s 4s 6s 7s P P"
LOOSE = "1m 4m 7m 9m 2p 5p 8p 1s 3s 7s E S P"


def opening(hand=HAND, number=1, honba=0, wind="E"):
    return dict(type="start_kyoku", tehais=[hand.split(), [], [], []],
                oya=0, bakaze=wind, kyoku=number, honba=honba, kyotaku=0,
                scores=[25000] * 4, dora_marker="9p")


def draw(tile, actor=0):
    return dict(type="tsumo", actor=actor, pai=tile)


def discard(tile, actor=0, drawn=True):
    return dict(type="dahai", actor=actor, pai=tile, tsumogiri=drawn)


def run(rows, match="game", fmt="unknown"):
    replay = Replay(match, 0, fmt)
    memory = StrategyMemory(match)
    return [memory.update(p) for p in replay.play(rows)]


class MemoryTests(unittest.TestCase):
    def test_actual_choice_recalculates(self):
        rows = [opening(), draw("9m")]
        keep = run(rows + [discard("9m")])
        change = run(rows + [discard("P", drawn=False)])
        self.assertEqual(keep[:2], change[:2])
        self.assertEqual(keep[0].strategy, keep[-1].strategy)
        self.assertEqual(keep[-1].strategy.shanten, 0)
        self.assertEqual(keep[-1].strategy.tsumo_estimate, (1500, 1500))
        self.assertIn(("6s", "7s"), keep[-1].strategy.links)
        self.assertIn("yakuhai", keep[-1].strategy.targets)
        self.assertNotIn("yakuhai", change[-1].strategy.targets)
        self.assertIn("targets", change[-1].changed)
        self.assertIsNone(change[-1].strategy.tsumo_estimate)
        self.assertGreater(change[-1].strategy.shanten, 0)

    def test_defense_specific_to_seat_and_red_identity(self):
        rows = [opening(LOOSE.replace("5p", "5pr")), draw("9s"), discard("9s"),
                draw("9p", 1), dict(type="reach", actor=1), discard("5p", 1),
                dict(type="reach_accepted", actor=1)]
        results = run(rows)
        self.assertEqual(results[-3].strategy.threats, ())
        s = results[-1].strategy
        self.assertEqual(s.stance, "fold")
        self.assertEqual(s.threats, (1,))
        self.assertEqual(dict(s.genbutsu), {1: ("0p",), 2: (), 3: ()})
        self.assertEqual(results[-1].changed, ())
        self.assertEqual(results[-1].decision_id, "game/1/6")
        self.assertEqual(s.fold_at_shanten, 2)

    def test_locked_and_unknown_ura(self):
        result = run([opening(), draw("9m"), dict(type="reach", actor=0), discard("9m")])[-1]
        self.assertEqual(result.strategy.stance, "locked")
        self.assertIsNone(result.strategy.tsumo_estimate)
        self.assertIsNone(result.strategy.fold_at_shanten)

    def test_repeat_advance_and_format(self):
        end = dict(type="end_kyoku")
        rows = [opening(LOOSE), draw("4s"), discard("4s"), draw("3m", 1),
                dict(type="reach", actor=1), discard("3m", 1),
                dict(type="ryukyoku", tehais=["hidden"]), end,
                opening(honba=1), end, opening(number=4)]
        out = run(rows, fmt="east_only")
        self.assertEqual(out[5].strategy.threats, (1,))
        self.assertEqual(out[6:8], [None, None])
        self.assertEqual(out[8].strategy, run([rows[8]], fmt="east_only")[0].strategy)
        self.assertEqual(out[8].decision_id, "game/2/8")
        self.assertEqual(out[8].changed, ("opening",))
        self.assertEqual(out[-1].strategy.phase, "last")
        self.assertEqual(run(rows)[-1].strategy.phase, "unknown")
        self.assertEqual(run(rows, fmt="hanchan")[-1].strategy.phase, "regular")

    def test_cross_match_and_close(self):
        memory = StrategyMemory("a")
        a = Replay("a", 0, "east_only")
        b = Replay("b", 0)
        memory.update(a.append(opening(number=4)))
        new = b.append(opening(number=4))
        with self.assertRaises(ValueError):
            memory.update(new)
        memory.close()
        with self.assertRaises(ValueError):
            memory.update(a.append(draw("2m")))
        fresh = StrategyMemory("b").update(new)
        self.assertEqual(fresh.strategy.phase, "unknown")
        self.assertEqual(fresh.decision_id, "b/1/0")

    def test_no_private_or_future_dependency(self):
        rows = [opening(), draw("9m"), discard("9m"), draw("6m", 1)]
        altered = rows[:-1] + [draw("8s", 1), discard("8s", 1)]
        altered[0] = opening()
        altered[0]["tehais"][1] = ["secret"]
        self.assertEqual(run(rows), run(altered)[:4])
        self.assertEqual(set(asdict(run(rows)[-1])), {"decision_id", "strategy", "changed"})

    def test_reject_gap_duplicate_and_private_draw_atomically(self):
        memory = StrategyMemory("game")
        rows = [opening(), draw("9m"), discard("9m"), draw("6m", 1)]
        p = list(Replay("game", 0).play(rows))
        memory.update(p[0])
        for bad in (p[0], p[2], replace(p[1], hand_id="2")):
            with self.assertRaises(ValueError):
                memory.update(bad)
        memory.update(p[1])
        memory.update(p[2])
        private = Event(dict(p[3].events[-1].to_dict(), payload={"tile": "6m"}))
        with self.assertRaisesRegex(ValueError, "private_draw"):
            memory.update(replace(p[3], events=p[2].events + (private,)))
        self.assertEqual(memory.update(p[3]), run(rows)[-1])

    def test_pon_and_upgrade(self):
        rows = [opening(), draw("9m"), discard("9m"), draw("P", 1), discard("P", 1),
                dict(type="pon", actor=0, target=1, pai="P", consumed=["P", "P"]),
                discard("7s", drawn=False)]
        for actor in (1, 2, 3):
            rows.extend([draw("2p", actor), discard("2p", actor)])
        rows.extend([draw("P"), dict(type="kakan", actor=0, pai="P", consumed=["P"] * 3),
                     dict(type="dora", dora_marker="2m"), draw("3s")])
        out = run(rows)
        self.assertNotIn("menzen_tsumo", out[5].strategy.targets)
        self.assertIn("yakuhai", out[-1].strategy.targets)
        self.assertEqual(dict(out[5].strategy.genbutsu)[1], ())

    def test_invalid_hand_and_unobserved_discard(self):
        for rows in ([opening(HAND.replace("1m", "?"))], [opening(), draw("?")],
                     [opening(), draw("9m"), discard("8m")]):
            with self.assertRaises(ValueError):
                run(rows)

    def test_red_choice_reprices_same_shape(self):
        rows = [opening(), draw("5pr")]
        normal = run(rows + [discard("5pr")])[-1].strategy
        red = run(rows + [discard("5p", drawn=False)])[-1].strategy
        self.assertEqual(normal.shanten, red.shanten)
        self.assertGreater(red.tsumo_estimate[0], normal.tsumo_estimate[0])

    def test_two_threats_lower_threshold(self):
        rows = [opening(), draw("9m"), discard("P", drawn=False)]
        for seat in (1, 2):
            rows.extend([draw("8m", seat), dict(type="reach", actor=seat), discard("8m", seat)])
        out = run(rows)
        self.assertEqual(out[5].strategy.stance, "caution")
        self.assertEqual(out[-1].strategy.fold_at_shanten, 1)
        self.assertEqual(out[-1].strategy.stance, "fold")

    def test_missing_action_and_boundary_reuse(self):
        with self.assertRaises(ValueError):
            run([opening(), draw("2m"), draw("2s", 1)])
        memory = StrategyMemory("game")
        first, end, new = Replay("game", 0).play([opening(), dict(type="end_kyoku"), opening()])
        memory.update(first)
        self.assertIsNone(memory.update(end))
        with self.assertRaises(ValueError):
            memory.update(replace(new, hand_id=first.hand_id))
        self.assertEqual(memory.update(new).changed, ("opening",))

    def test_win_stops_strategy(self):
        rows = [opening(), draw("5s"), dict(type="hora", actor=0, target=0, pai="5s"),
                dict(type="end_kyoku")]
        self.assertEqual(run(rows)[-2:], [None, None])
