"""Local Akagi and a simulated App Server, without any screen or network I/O."""
import sys
import tempfile
import time
import unittest
from pathlib import Path

from src import akagi
from src.codex_client.client import DecisionClient
from src.domain import Request, State
from src.mahjong.actions import ActionRules, Window, enumerate_actions
from src.mahjong.defense import defense_facts
from src.mahjong.ukeire import for_discards
from src.replay import Replay


@unittest.skipUnless(akagi.WORKER.is_file(), "build akagi-worker first")
class OfflineChain(unittest.TestCase):
    def test_visible_draw_to_validated_answer(self):
        hand = "1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P".split()
        start = dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0, honba=0,
                     kyotaku=0, scores=[25000]*4, dora_marker="2p",
                     tehais=[hand, *[["?"]*13 for _ in range(3)]])
        replay = Replay("offline", 0, "east_only")
        replay.append(start)
        prefix = replay.append(dict(type="tsumo", actor=0, pai="9m"))
        data = prefix.opening.to_dict()
        tile = prefix.events[-1].payload["tile"]
        data["hand"].append(tile)
        data.update(draw=tile, remaining=69, history_complete=True,
                    rule_profile="fixture", riichi=[False]*4)
        state = State(data)
        legal = enumerate_actions(state, Window("draw", frozenset()),
                                  ActionRules("fixture", "strict", "off"))
        actions = legal.require_complete()
        ref = akagi.decide(prefix, prefix.decision_id, legal, timeout_ms=5000)
        candidates = for_discards(state, actions)
        self.assertIn(ref.action_id, candidates)
        facts = defense_facts(state, actions, prefix.events)
        req = Request(dict(schema_version=1, mode="deep", decision_id=prefix.decision_id,
                           state=data, actions=[a.to_dict() for a in actions],
                           facts={k: v.to_dict() for k, v in facts.items()}, akagi=ref.to_dict()))
        with tempfile.TemporaryDirectory() as folder, DecisionClient() as client:
            client._command = [sys.executable, "-B", str(Path(__file__).with_name("peer.py").resolve()),
                               "ok", str(Path(folder)/"trace")]
            self.assertEqual(client.warmup(deadline=time.monotonic()+5).status, "ok")
            outcome = client.decide(req, legal, deadline=time.monotonic()+5)
            self.assertTrue(outcome.warm)
            self.assertEqual(outcome.status, "ok", outcome.code)
            req.validate_answer(outcome.answer)
            self.assertIn(outcome.answer.action_id, candidates)
            retry = client.decide(req, legal, deadline=time.monotonic()+5)
            self.assertEqual(retry.code, "duplicate_or_stale")
            self.assertFalse(retry.sent)
