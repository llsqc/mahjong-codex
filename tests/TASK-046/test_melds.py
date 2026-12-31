import unittest

from src.domain import Action
from src.replay.simulation import snapshot
from src.replay.simulation.melds import Hand, FILL, chi, furiten, kan, rob, run


class MeldTests(unittest.TestCase):
    def test_chi_direction_and_identity(self):
        h = chi(3)
        self.assertEqual(h.state.melds[0][0]["consumed"], ("0m", "6m"))
        self.assertEqual(h.state.discards[3][0]["called_by"], 0)
        self.assertEqual(chi(2).trace[0]["actions"], [])

    def test_closed_and_open_kans(self):
        for kind in ("ankan", "daiminkan", "kakan"):
            with self.subTest(kind=kind):
                h = kan(kind)
                group, = h.state.melds[0]
                self.assertEqual(group["kind"], kind)
                self.assertEqual(group["consumed"].count("0m"), int(kind != "daiminkan"))
                self.assertEqual(group.get("tile"), dict(daiminkan="0m", kakan="5m").get(kind))
                self.assertEqual(h.state.draw, "6s")
                self.assertEqual(len(h.state.hand), 11)
                self.assertEqual(h.state.dora_indicators, ("9p", "8s"))
                self.assertNotIn("0m", h.state.hand)

    def test_missing_pon_and_wrong_red(self):
        h = Hand("invalid", "5m 5m 5m " + FILL, 0)
        h.add("tsumo", actor=0, pai="5mr")
        with self.assertRaisesRegex(ValueError, "pon_required"):
            h.state.validate_action(Action(dict(id="bad", kind="kakan", tile="0m",
                                                consumed=["5m"] * 3)))
        with self.assertRaisesRegex(ValueError, "consumed"):
            h.state.validate_action(Action(dict(id="bad", kind="ankan", consumed=["5m"] * 4)))
        self.assertFalse(h.probe("kakan").complete)

    def test_rob_requires_verified_event(self):
        h = rob("chankan")
        plain, missing, confirmed = h.trace
        self.assertIn("5m", plain["waits"])
        self.assertFalse(plain["actions"])
        self.assertEqual(missing["id"], confirmed["id"])
        self.assertIn("win_unknown", missing["reasons"])
        self.assertFalse(missing["complete"])
        self.assertTrue(confirmed["complete"])
        self.assertEqual(h.prefix.events[-1].payload["target"], 3)
        self.assertTrue(h.prefix.ended)

    def test_rob_closed_only_kokushi(self):
        self.assertFalse(rob("ordinary").trace[0]["actions"])
        self.assertEqual(rob("kokushi").prefix.events[-1].kind, "ron")

    def test_furiten(self):
        for mode, after in (("temporary", "clear"), ("riichi", "riichi")):
            before, missed, next_turn = furiten(mode).trace[-3:]
            self.assertTrue(before["complete"])
            self.assertEqual(missed["passed"], mode)
            self.assertEqual(next_turn["passed"], after)
            self.assertEqual(next_turn["complete"], mode == "temporary")
        self.assertTrue(furiten("river").trace[0]["river"])

    def test_projection_and_order(self):
        h = Hand("projection", "5m 5m 5m " + FILL, 2)
        h.add("tsumo", actor=2, pai="9m")
        self.assertIsNone(h.prefix.events[-1].payload["tile"])
        with self.assertRaisesRegex(ValueError, "source_order"):
            h.add("dahai", actor=2, pai="9m", tsumogiri=True, seq=5)

    def test_interface_limits(self):
        with self.assertRaisesRegex(ValueError, "unsupported_event"):
            snapshot(chi(3).prefix)
        with self.assertRaisesRegex(ValueError, "unsupported_mjai"):
            furiten("temporary").add("pass", actor=0)

    def test_repeatable(self):
        first = list(run())
        self.assertEqual(len(first), 24)
        self.assertEqual(first, list(run()))
