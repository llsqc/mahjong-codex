"""In-memory TASK-100 fixtures. No live inputs or inference providers."""
from dataclasses import dataclass

from src.decision.unified import Snapshot
from src.domain import State
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.mahjong.actions.eligibility import scoring_eligibility
from src.mahjong.scoring import Events
from src.web.match import Matcher
from src.web.state import Tracker


def draw(actor, tile="?"):
    return dict(type="tsumo", actor=actor, pai=tile)


def discard(actor, tile, drawn=True):
    return dict(type="dahai", actor=actor, pai=tile, tsumogiri=drawn)


def opening(fmt, hand, dealer):
    return (dict(type="start_game", id=0),
            dict(type="start_kyoku", bakaze="S" if fmt == "hanchan" else "E",
                 kyoku=dealer + 1, oya=dealer, honba=0, kyotaku=0,
                 scores=[25000] * 4, dora_marker="9p",
                 tehais=[hand.split(), [], [], []]))


class Stream:
    """Keep event and simulated reply sequence numbers on one clock."""
    def __init__(self, fmt):
        self.tracker = Tracker("fixture", fmt)
        self.matcher = Matcher()
        self.seq = 0
        self.turn = None

    def row(self, kind, stamp, now, **fields):
        self.seq += 1
        return dict(kind=kind, epoch=1, seq=self.seq, live=True, seen=now,
                    data=dict(kind=kind, ts_ms=stamp, **fields))

    def event(self, event, stamp, now=1, evidence=None):
        row = self.row("mjai_event", stamp, now, event=event)
        self.raw = self.tracker.feed(row)
        result = self.raw if evidence is None else evidence(self.raw["prefix"])
        self.result = result["legal"]
        self.turn = (dict(result, deadline=now + 5)
                     if self.result is not None and self.result.complete else None)
        return self.matcher.feed(row, turn=self.turn, now=now)

    def reply(self, trigger, action, stamp, now=1):
        row = self.row("bot_reaction", stamp, now, actor_id=0,
                       trigger=trigger, action=action)
        return self.matcher.feed(row, turn=self.turn, now=now)


@dataclass(frozen=True)
class Case:
    events: tuple
    action: dict
    window: Window
    scoring: Events
    # Explicit expected board changes from the opening, independent of Tracker.
    changes: dict

    def evidence(self, prefix, *, passed=PassedWin.CLEAR):
        rules = ActionRules("fixture", "strict", "off")
        data = dict(prefix.opening.to_dict(), history_complete=True,
                    riichi=[False] * 4, rule_profile=rules.profile,
                    remaining=70 - sum(e.kind == "draw" for e in prefix.events))
        state = State(dict(data, **self.changes))
        snapshot = Snapshot(prefix, state, self.window, rules, passed, self.scoring)
        legal = enumerate_actions(state, self.window, rules, passed=passed,
                                  eligible=scoring_eligibility(self.scoring))
        return dict(prefix=prefix, snapshot=snapshot, legal=legal)


def cases(fmt):
    hand = "4m 5mr 5m 6m 7m 1p 3p 7p 9s 2s 4s E S"
    yield "chi", Case(
        (*opening(fmt, hand, 3), draw(3), discard(3, "4m")),
        dict(type="chi", actor=0, target=3, pai="4m", consumed=["5mr", "6m"]),
        Window("discard", frozenset({"chi", "pass"}), 3, "4m"), Events(),
        dict(discards=[[], [], [], ["4m"]]))

    hand = "5m 5m 5m 1p 3p 7p 9s 2s 4s E S W N"
    for kind, count in (("pon", 2), ("daiminkan", 3)):
        yield kind, Case(
            (*opening(fmt, hand, 2), draw(2), discard(2, "5mr")),
            dict(type=kind, actor=0, target=2, pai="5mr", consumed=["5m"] * count),
            Window("discard", frozenset({"pon", "daiminkan", "pass"}), 2, "0m"),
            Events(), dict(discards=[[], [], ["0m"], []]))

    hand = "1m 2m 3m 1p 2p 3p 4s 5s 6s 7s 8s P P"
    yield "riichi", Case(
        (*opening(fmt, hand, 0), draw(0, "5mr")),
        dict(type="reach", actor=0, pai="5mr", tsumogiri=True),
        Window("draw", frozenset({"riichi"})), Events(first_draw=True),
        dict(hand="1m 2m 3m 1p 2p 3p 4s 5s 6s 7s 8s 5z 5z 0m".split(), draw="0m"))

    # No ordinary yaku on 5m. Seat 3 upgrades the exposed triplet with red five.
    hand = "4m 6m 1p 2p 3p 7s 8s 9s 2s 2s 2s N N"
    yield "ron", Case(
        (*opening(fmt, hand, 1), draw(1), discard(1, "5m"),
         dict(type="pon", actor=3, target=1, pai="5m", consumed=["5m"] * 2),
         discard(3, "8p", False), draw(0, "1s"), discard(0, "1s"),
         draw(1), discard(1, "2p"), draw(2), discard(2, "3p"), draw(3),
         dict(type="kakan", actor=3, pai="5mr", consumed=["5m"] * 3)),
        dict(type="hora", actor=0, target=3, pai="5mr"),
        Window("kakan", frozenset({"ron", "pass"}), 3, "0m"), Events(kan_win=True),
        dict(discards=[["1s"], [dict(tile="5m", called_by=3), "2p"], ["3p"], ["8p"]],
             melds=[[], [], [], [dict(kind="kakan", target=1, tile="0m",
                                      consumed=["5m"] * 3)]]))
