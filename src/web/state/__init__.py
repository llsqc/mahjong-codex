"""Ordered, single-match projection of sanitized four-player MJAI events."""
from collections import Counter
from dataclasses import replace

from src.decision.unified import Snapshot
from src.domain import Action, State
from src.domain.core import check, integer
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.mahjong.scoring import Events
from src.mahjong.shanten import calculate
from src.replay import Replay

__all__ = ["Tracker"]

_RULES = ActionRules("web", "strict", "waits")
_CALLS = ("chi", "pon", "daiminkan")
_KANS = ("ankan", "kakan", "daiminkan")


class Tracker:
    """Discard this tracker after any sync failure. Guard owns full-row continuity."""

    def __init__(self, match_id, match_format):
        check(match_format in ("east_only", "hanchan"), "format")
        check(type(match_id) is str and match_id.strip() and "/" not in match_id, "match")
        self._match = match_id
        self._format = match_format
        self._epoch = None
        self._seq = 0
        self._failed = False
        self._replay = None
        self._hand = None

    def feed(self, row):
        check(not self._failed, "desynchronized")
        try:
            return self._feed(row)
        except (ValueError, KeyError, TypeError, IndexError, AttributeError):
            self._failed = True
            raise ValueError("web_state_invalid") from None

    def _feed(self, row):
        check(row["kind"] == row["data"]["kind"] == "mjai_event", "kind")
        epoch = integer(row["epoch"], 1)
        # bot_reaction rows share the outer sequence but are never fed here.
        self._seq = integer(row["seq"], self._seq + 1)
        check(self._epoch in (None, epoch), "epoch")
        self._epoch = epoch
        event = row["data"]["event"]
        kind = event["type"]
        if self._replay is None:
            check(kind == "start_game", "start")
            self._replay = Replay(self._match, event["id"], self._format)
        prefix = self._replay.append(event)
        result = dict(prefix=prefix, snapshot=None, legal=None)
        if prefix is None:
            return result
        if kind == "start_kyoku":
            self._hand = _Hand(prefix.opening)
        else:
            self._hand.advance(prefix, kind, result)
        return result


class _Hand:
    def __init__(self, opening):
        check(None not in (*opening.hand, *opening.scores, opening.dealer,
                           opening.round_wind, opening.round_number, opening.honba,
                           opening.sticks, *opening.dora_indicators), "opening")
        self.me = opening.self
        self.data = dict(opening.to_dict(), riichi=[False]*4, remaining=70,
                         history_complete=True, rule_profile=_RULES.profile)
        self.turn = opening.dealer
        self.phase = "opening"
        self.accept = None
        self.kans = 0
        self.passed = PassedWin.CLEAR
        self.winners = set()
        self.winning_tile = None

    def advance(self, prefix, kind, result):
        d = self.data
        if kind in ("reach", "reach_accepted", "dora", "ryukyoku", "end_kyoku"):
            self._marker(prefix.markers[-1])
            State(d)
            return

        e = prefix.events[-1]
        a, move = e.actor, e.kind
        payload = e.to_dict()["payload"]
        tile = payload.get("tile")
        previous = self.phase
        if move in ("ron", "tsumo"):
            self._win(a, payload, move)
            return
        check(self.accept is None, "missing_acceptance")
        if move == "draw":
            expected = (self.turn + 1) % 4 if previous == "river" else self.turn
            check(previous in ("opening", "river", "kan") and a == expected, "draw_order")
            check(previous == "kan" or self._dora_current(), "missing_dora")
            d["remaining"] -= 1
            if a == self.me:
                check(tile is not None, "own_draw")
                d["hand"].append(tile)
                d["draw"] = tile
                self.passed = self.passed.own_draw(riichi=d["riichi"][a])
            self.phase = "draw"
        elif move in ("discard", "riichi"):
            check(a == self.turn and previous in ("draw", "call", "reach"), "discard_order")
            check(previous != "call" or not payload["tsumogiri"], "call_discard")
            check(not d["riichi"][a] or payload["tsumogiri"], "locked")
            if a == self.me:
                State(d).validate_action(Action(dict(id="played", kind=move, **payload)))
                d["hand"].remove(tile)
                d["draw"] = None
                if move == "riichi":
                    check(calculate(d["hand"], d["melds"][a]).minimum == 0, "tenpai")
            if move == "riichi":
                self.accept = a
            d["discards"][a].append(payload)
            self.phase = "river"
        else:
            self._meld(a, move, payload)
        self.turn = a
        state = State(d)
        if a == self.me and self.phase in ("draw", "call"):
            self._decision(prefix, state, previous == "kan", result)
        elif a != self.me and (self.phase == "river" or move in ("ankan", "kakan")):
            # A possible missed wait cannot be resolved from a bot response.
            if calculate(state.hand, state.melds[self.me]).minimum == 0:
                self.passed = PassedWin.UNKNOWN

    def _dora_current(self):
        return len(self.data["dora_indicators"]) == self.kans + 1

    def _marker(self, marker):
        d, a = self.data, marker.actor
        if marker.kind == "reach":
            check(self.phase == "draw" and a == self.turn and not d["riichi"][a]
                  and d["remaining"] >= 4 and d["scores"][a] >= 1000
                  and all(g["kind"] == "ankan" for g in d["melds"][a]), "reach")
            self.phase = "reach"
        elif marker.kind == "reach_accepted":
            check(self.phase == "river" and a == self.accept, "acceptance")
            d["riichi"][a] = True
            d["scores"][a] -= 1000
            d["sticks"] += 1
            self.accept = None
        elif marker.kind == "dora":
            check(not self._dora_current() and self.phase in ("kan", "draw", "river"), "dora")
            d["dora_indicators"].append(marker.tile)
        elif marker.kind == "ryukyoku":
            check(self.phase not in ("win", "ron", "end"), "result")
            self.phase = "end"
        else:
            check(self.phase in ("win", "ron", "end"), "missing_result")
            self.phase = "end"

    def _win(self, actor, payload, move):
        if move == "tsumo":
            check(self.phase == "draw" and actor == self.turn, "win")
            if actor == self.me:
                check(payload.get("tile", self.data["draw"]) == self.data["draw"], "tile")
        else:
            check(self.phase in ("river", "kan", "ron") and payload["target"] == self.turn
                  and actor not in self.winners, "ron")
            if self.phase == "river":
                self.winning_tile = self.data["discards"][self.turn][-1]["tile"]
            elif self.phase == "kan":
                group = self.data["melds"][self.turn][-1]
                check(group["kind"] != "daiminkan", "kan")
                self.winning_tile = group.get("tile", group["consumed"][0])
            check(payload.get("tile", self.winning_tile) == self.winning_tile, "tile")
            self.winners.add(actor)
        self.phase = "ron" if move == "ron" else "win"

    def _meld(self, a, move, payload):
        d = self.data
        groups = d["melds"][a]
        if a == self.me:
            State(d).validate_action(Action(dict(id="played", kind=move, **payload)))
        if move in _CALLS:
            check(self.phase == "river" and self.turn == payload["target"]
                  and d["remaining"] and not d["riichi"][a] and self._dora_current(), "call")
            last = d["discards"][self.turn][-1]
            check(last["tile"] == payload["tile"], "called_tile")
            last["called_by"] = a
        else:
            check(self.phase == "draw" and self.turn == a, "kan_order")
        if move == "kakan":
            pon = next((g for g in groups if g["kind"] == "pon" and
                        Counter([g["tile"], *g["consumed"]]) == Counter(payload["consumed"])), None)
            check(pon is not None, "pon")
            groups.remove(pon)
            payload["target"] = pon["target"]
        if move in _KANS:
            check(d["remaining"] and self.kans < 4 and self._dora_current(), "kan")
            self.kans += 1
            self.phase = "kan"
        else:
            self.phase = "call"
        if a == self.me:
            removed = [payload["tile"]] if move == "kakan" else payload["consumed"]
            for t in removed:
                d["hand"].remove(t)
            d["draw"] = None
        groups.append(dict(kind=move, **payload))

    def _decision(self, prefix, state, replacement, result):
        if (self.passed is PassedWin.UNKNOWN or state.riichi[self.me]
                or min(state.scores) < 0
                or not self._dora_current() or (replacement and not state.remaining)):
            return
        first = not any(state.melds) and not state.discards[self.me]
        if first and len({t for t in state.hand if t[1] == "z" or t[0] in "19"}) >= 9:
            return  # nine terminals/honors abort is outside the v1 action vocabulary
        phase = "draw" if self.phase == "draw" else "after_call"
        # Empty is a hypothesis only. 018 rejects it on ANY special option,
        # including a possible win with unverified eligibility.
        window = Window(phase, frozenset())
        legal = enumerate_actions(state, window, _RULES, passed=self.passed)
        if not legal.complete:
            return
        if phase == "after_call" and {a.tile for a in legal.actions} != set(state.hand):
            return  # kuikae policy could change the set
        if phase == "draw" and (state.remaining < 4 or state.scores[self.me] < 1000):
            # No room metadata. Suppress a discard-only result if relaxing
            # the usual declaration thresholds could expose a riichi choice.
            loose = replace(_RULES, riichi_min_remaining=0,
                            riichi_min_score=0)
            if not enumerate_actions(state, window, loose, passed=self.passed).complete:
                return
        scoring = Events(first_draw=first,
                         last=state.remaining == 0, kan_win=replacement)
        result.update(snapshot=Snapshot(prefix, state, window, _RULES, self.passed, scoring),
                      legal=legal)
