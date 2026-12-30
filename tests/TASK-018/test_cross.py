import unittest

from test_actions import READY, board, react, draw, PassedWin
from src.mahjong.actions.eligibility import scoring_eligibility
from src.mahjong.scoring import Events, score
from src.mahjong.ukeire import for_discards


class Integration(unittest.TestCase):
    def test_ron_and_passed_win(self):
        eligible = scoring_eligibility(Events())
        result = react(READY, "6m", "ron pass", target=1, eligible=eligible)
        self.assertEqual([a.kind for a in result.require_complete()], ["ron", "pass"])
        self.assertFalse(react(READY, "6m", "", target=1, eligible=eligible,
                               passed=PassedWin.TEMPORARY).actions)
        self.assertIn("win_unknown", react(READY, "6m", "ron pass", target=1,
                                           eligible=scoring_eligibility(None)).reasons)

    def test_dora_alone_not_yaku(self):
        hand = "1m 3m 4m 0m 6m 2p 3p 4p 5p 5p 6s 7s 8s"
        result = react(hand, "2m", "", target=1, eligible=scoring_eligibility(Events()),
                       dora_indicators=["4m"])
        self.assertFalse(result.actions)
        self.assertNotIn("win_unknown", result.reasons)

    def test_self_draw_scoring_and_discard_coverage(self):
        state = board(READY+" 6m", "6m", dora_indicators=["9p"])
        moves = draw(state, "tsumo riichi", eligible=scoring_eligibility(Events())).require_complete()
        win, = [a for a in moves if a.kind == "tsumo"]
        self.assertGreater(score(state, win).deltas[state.self], 0)
        self.assertEqual(set(for_discards(state, moves)),
                         {a.id for a in moves if a.kind in ("discard", "riichi")})
