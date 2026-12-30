from collections import Counter
from collections.abc import Mapping

from .core import Record, Tile, array, check, fields, integer, label, seat

CALLS = ("chi", "pon", "daiminkan")
MELDS = (*CALLS, "ankan", "kakan")


def validate_move(d, actor=None, *, meld=False):
    kind = label(d.get("kind"))
    if kind in ("discard", "riichi"):
        fields(d, "kind tile tsumogiri")
        check(type(d["tsumogiri"]) is bool, "tsumogiri")
    elif kind in CALLS:
        fields(d, "kind tile consumed target")
    elif kind == "ankan":
        fields(d, "kind consumed")
    elif kind == "kakan":
        fields(d, "kind tile consumed target" if meld else "kind tile consumed")
    elif kind in ("ron", "tsumo"):
        fields(d, "kind target", "tile")
    else:
        check(kind == "pass", "kind")
        fields(d, "kind")

    if "target" in d:
        target = seat(d["target"])
        if actor is not None:
            check((target == actor) == (kind == "tsumo"), "target")
            if kind == "chi":
                check(target == (actor + 3) % 4, "chi_target")
    if "tile" in d:
        Tile(d["tile"])
    if kind in MELDS:
        n = {"chi": 2, "pon": 2, "ankan": 4}.get(kind, 3)
        tiles = [Tile(t).base for t in array(d["consumed"], n)]
        if kind != "ankan":
            tiles.append(Tile(d["tile"]).base)
        if kind == "chi":
            start = min(tiles)
            expected = [str(int(start[0]) + i) + start[1] for i in range(3)]
            check(start[1] != "z" and sorted(tiles) == expected, "sequence")
        else:
            check(len(set(tiles)) == 1, "group")


class Action(Record):
    id: str
    kind: str

    __slots__ = ()

    @staticmethod
    def validate(d):
        label(d.get("id"))
        validate_move({k: v for k, v in d.items() if k != "id"})

    def signature(self):
        return (self.kind, getattr(self, "target", None), getattr(self, "tile", None),
                getattr(self, "tsumogiri", None), tuple(sorted(getattr(self, "consumed", ()))))


class State(Record):
    match_format: str
    round_wind: str | None
    round_number: int | None
    honba: int | None
    sticks: int | None
    self: int
    dealer: int | None
    scores: tuple[int | None, ...]
    hand: tuple[str | None, ...]
    draw: str | None
    discards: tuple[tuple[str | Mapping, ...], ...]
    melds: tuple[tuple[Mapping, ...], ...]
    dora_indicators: tuple[str | None, ...]

    __slots__ = ()

    @staticmethod
    def validate(d):
        fields(d, "match_format round_wind round_number honba sticks self dealer "
               "scores hand draw discards melds dora_indicators",
               "riichi remaining rule_profile history_complete")
        check(d["match_format"] in ("unknown", "east_only", "hanchan"), "format")
        check(d["round_wind"] in (None, "E", "S", "W", "N"), "wind")
        for key, low, high in (("round_number", 1, 4), ("honba", 0, None),
                               ("sticks", 0, None), ("remaining", 0, 70), ("dealer", 0, 3)):
            if d.get(key) is not None:
                integer(d[key], low, high)
        me = seat(d["self"])
        for score in array(d["scores"], 4):
            if score is not None:
                integer(score)
        if d.get("riichi") is not None:
            for flag in array(d["riichi"], 4):
                check(flag is None or type(flag) is bool, "riichi")
        if d.get("history_complete") is not None:
            check(type(d["history_complete"]) is bool, "history")
        if d.get("rule_profile") is not None:
            label(d["rule_profile"])

        hand = array(d["hand"])
        indicators = array(d["dora_indicators"])
        check(len(indicators) <= 5, "dora")
        visible = hand + indicators
        called = Counter()
        for actor, river in enumerate(array(d["discards"], 4)):
            for entry in array(river):
                if type(entry) is str:
                    visible.append(entry)
                    continue
                fields(entry, "tile", "called_by tsumogiri")
                Tile(entry["tile"])
                flag = entry.get("tsumogiri")
                check(flag is None or type(flag) is bool, "discard")
                if entry.get("called_by") is None:
                    visible.append(entry["tile"])
                else:
                    caller = seat(entry["called_by"])
                    check(caller != actor, "caller")
                    called[actor, caller, entry["tile"]] += 1

        taken = Counter()
        for actor, groups in enumerate(array(d["melds"], 4)):
            check(len(array(groups)) <= 4, "meld_count")
            for group in groups:
                check(type(group) is dict and group.get("kind") in MELDS, "meld")
                validate_move(group, actor, meld=True)
                visible.extend(group["consumed"])
                if group["kind"] != "ankan":
                    visible.append(group["tile"])
                    # Kakan's tile is the added tile. The earlier pon supplied the call.
                    if group["kind"] == "kakan":
                        for tile in sorted(set(group["consumed"])):
                            key = group["target"], actor, tile
                            if called[key] > taken[key]:
                                taken[key] += 1
                                break
                        else:
                            check(not d.get("history_complete"), "missing_pon")
                    else:
                        taken[group["target"], actor, group["tile"]] += 1
        check(called <= taken and (not d.get("history_complete") or called == taken), "calls")
        counts = Counter(Tile(t).base for t in visible if t is not None)
        check(all(n <= 4 for n in counts.values()), "tile_count")
        effective = len(hand) + 3 * len(d["melds"][me])
        check(effective in (13, 14), "hand_size")
        if d["draw"] is not None:
            check(Tile(d["draw"]) in hand and effective == 14, "draw")

    def validate_action(self, action):
        check(isinstance(action, Action), "action")
        move = action.to_dict()
        del move["id"]
        validate_move(move, self.self)
        kind = action.kind
        hand = Counter(self.hand)
        effective = len(self.hand) + 3 * len(self.melds[self.self])
        if kind != "pass":
            check((effective == 14) == (kind in ("discard", "riichi", "ankan", "kakan", "tsumo")),
                  "action_phase")
        if kind in CALLS:
            river = self.discards[action.target]
            check(river, "missing_discard")
            last = river[-1]
            if isinstance(last, Mapping):
                check(last.get("called_by") is None, "already_called")
                last = last["tile"]
            check(action.tile == last, "incoming_tile")
        if kind in ("discard", "riichi"):
            if kind == "riichi":
                check(all(g["kind"] == "ankan" for g in self.melds[self.self]), "open_riichi")
            if action.tsumogiri:
                check(action.tile == self.draw, "draw_discard")
            else:
                if self.draw is not None:
                    hand[self.draw] -= 1
                check(hand[action.tile] > 0, "hand_discard")
        elif kind == "tsumo":
            check(self.draw is not None and getattr(action, "tile", self.draw) == self.draw, "tsumo")
        elif kind == "kakan":
            check(hand[action.tile] > 0 and any(
                g["kind"] == "pon" and Counter((*g["consumed"], g["tile"])) == Counter(action.consumed)
                for g in self.melds[self.self]), "pon_required")
        elif kind in MELDS:
            check(Counter(action.consumed) <= hand, "consumed")


class Event(Record):
    match_id: str
    hand_id: str
    seq: int
    actor: int
    kind: str
    payload: Mapping

    __slots__ = ()

    @staticmethod
    def validate(d):
        fields(d, "match_id hand_id seq actor kind payload")
        label(d["match_id"])
        label(d["hand_id"])
        integer(d["seq"], 0)
        actor = seat(d["actor"])
        payload = d["payload"]
        if d["kind"] == "draw":
            fields(payload, "tile")
            if payload["tile"] is not None:
                Tile(payload["tile"])
        else:
            check(type(payload) is dict and "kind" not in payload, "payload")
            validate_move(dict(payload, kind=d["kind"]), actor)


def event_prefix(events, self_seat):
    """One visible, contiguous hand prefix. A gap requires resynchronization."""
    seat(self_seat)
    result = []
    for event in events:
        check(isinstance(event, Event), "event")
        if event.kind == "draw" and event.actor != self_seat:
            check(event.payload["tile"] is None, "private_draw")
        if result:
            prev = result[-1]
            check((prev.match_id, prev.hand_id, prev.seq + 1) ==
                  (event.match_id, event.hand_id, event.seq), "event_order")
        result.append(event)
    return tuple(result)


def match_signature(signature, legal_actions):
    """Resolve a TASK-004 signature without guessing IDs or breaking ties."""
    check(type(signature) is dict and "id" not in signature, "signature")
    check(isinstance(legal_actions, (tuple, list)), "legal_actions")
    partial = signature.get("kind") == "riichi" and "tsumogiri" not in signature
    move = signature.copy()
    if partial:
        move["tsumogiri"] = False
    validate_move(move)
    expected = signature.copy()
    if "consumed" in expected:
        expected["consumed"] = sorted(expected["consumed"])
    candidates = []
    for action in legal_actions:
        check(isinstance(action, Action), "action")
        actual = action.to_dict()
        del actual["id"]
        if partial:
            actual.pop("tsumogiri", None)
        if signature.get("kind") in ("ron", "tsumo") and "tile" not in signature:
            actual.pop("tile", None)
        if "consumed" in actual:
            actual["consumed"].sort()
        if actual == expected:
            candidates.append(action)
    check(len(candidates) == 1, "ambiguous_or_missing")
    return candidates[0]
