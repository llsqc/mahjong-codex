"""Synthetic single-hand probes. Buttons and missed-win choices are fixture inputs."""
from src.domain import State
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.mahjong.actions.eligibility import scoring_eligibility
from src.mahjong.scoring import Events, score
from src.replay import Replay
from src.state.memory import StrategyMemory

RULES = ActionRules("synthetic", "strict", "off")


def check(condition, label):
    if not condition:
        raise ValueError(label)


class Hand:
    def __init__(self, name, tiles, dealer):
        self.replay = Replay(name, 0, "east_only")
        self.memory = StrategyMemory(name)
        self.passed = PassedWin.CLEAR
        self.trace = []
        self.add("start_kyoku", tehais=[tiles.split(), [], [], []], oya=dealer,
                 scores=[25000] * 4, bakaze="E", kyoku=dealer + 1, honba=0,
                 kyotaku=0, dora_marker="9p")

    def add(self, kind, **row):
        p = self.replay.append(dict(type=kind, **row))
        summary = self.memory.update(p)
        self.prefix = p
        if summary is None:
            self.state = None
            return
        check(summary.decision_id == p.decision_id, "cursor")
        # TASK-032 exposes only Summary. Read its immutable State in this adapter.
        data = self.memory._state.to_dict()
        data.update(history_complete=True, rule_profile=RULES.profile,
                    remaining=70 - sum(e.kind == "draw" for e in p.events))
        self.state = State(data)
        if kind == "tsumo" and row["actor"] == 0:
            self.passed = self.passed.own_draw(riichi=self.state.riichi[0])

    def turn(self, seat, tile):
        self.add("tsumo", actor=seat, pai=tile if seat == 0 else "?")
        self.add("dahai", actor=seat, pai=tile, tsumogiri=True)

    def probe(self, buttons="", *, events=Events()):
        e = self.prefix.events[-1]
        if e.actor == 0:
            phase = "draw" if e.kind == "draw" else "after_call"
            window = Window(phase, frozenset(buttons.split()))
        else:
            tile = e.payload["consumed"][0] if e.kind == "ankan" else e.payload["tile"]
            window = Window(e.kind, frozenset(buttons.split()), e.actor, tile)
        result = enumerate_actions(self.state, window, RULES, passed=self.passed,
                                   eligible=scoring_eligibility(events))
        self.trace.append(dict(id=self.prefix.decision_id, phase=window.phase,
                               buttons=sorted(window.buttons), kan_win=events.kan_win,
                               complete=result.complete, passed=self.passed.value,
                               waits=sorted(result.waits or ()), river=result.river_furiten,
                               reasons=result.reasons,
                               actions=[a.to_dict() for a in result.actions]))
        return result

    def decline(self):
        result = self.probe("ron pass")
        check({a.kind for a in result.require_complete()} == {"ron", "pass"}, "pass")
        # MJAI has no pass row. The script chooses pass at this verified opportunity.
        self.passed = self.passed.decline(missed=True, riichi=self.state.riichi[0])

    def blocked(self):
        r = self.probe()
        check(not r.actions and r.reasons == ("no_decision",), "unexpected action")
        return r


FILL = "1p 3p 7p 9s 2s 4s E S W N"


def chi(seat):
    h = Hand(f"chi-{seat}", "4m 5mr 5m 6m 7m 1p 3p 7p 9s 2s 4s E S", seat)
    h.turn(seat, "4m")
    if seat != 3:
        h.blocked()
        return h
    moves = h.probe("chi pass").require_complete()
    check({tuple(sorted(a.consumed)) for a in moves if a.kind == "chi"}
          == {("0m", "6m"), ("5m", "6m")}, "chi choices")
    h.add("chi", actor=0, target=3, pai="4m", consumed=["5mr", "6m"])
    discards = h.probe().require_complete()
    check(not {"4m", "7m"} & {a.tile for a in discards}, "kuikae")
    check("5m" in h.state.hand and "0m" not in h.state.hand, "chi red")
    return h


def kan(kind):
    h = Hand(kind, "5m 5m 5m " + FILL, 0 if kind == "ankan" else 2)
    if kind == "ankan":
        h.add("tsumo", actor=0, pai="5mr")
        moves = h.probe("ankan").require_complete()
        check(any(a.kind == kind and a.consumed == ("0m", "5m", "5m", "5m")
                  for a in moves), "ankan")
        h.add(kind, actor=0, consumed=["5m"] * 3 + ["5mr"])
    else:
        h.turn(2, "5mr")
        moves = h.probe("pon daiminkan pass").require_complete()
        check({(a.kind, a.tile, a.consumed) for a in moves if a.kind != "pass"}
              == {("pon", "0m", ("5m",) * 2), ("daiminkan", "0m", ("5m",) * 3)}, "calls")
        if kind == "daiminkan":
            h.add(kind, actor=0, target=2, pai="5mr", consumed=["5m"] * 3)
        else:
            h.add("pon", actor=0, target=2, pai="5mr", consumed=["5m"] * 2)
            check("5m" not in {a.tile for a in h.probe().require_complete()}, "pon swap")
            h.add("dahai", actor=0, pai="E", tsumogiri=False)
            for seat, tile in enumerate(("1s", "2p", "3s"), 1):
                h.turn(seat, tile)
            h.add("tsumo", actor=0, pai="8p")
            moves = h.probe("kakan").require_complete()
            check(any(a.kind == kind and a.tile == "5m" and
                      a.consumed == ("0m", "5m", "5m") for a in moves), "upgrade")
            h.add(kind, actor=0, pai="5m", consumed=["5mr", "5m", "5m"])
        check(h.state.discards[2][0]["called_by"] == 0 and
              h.state.melds[0][0]["target"] == 2, "source")
    check(len(h.state.melds[0]) == 1 and h.state.melds[0][0]["kind"] == kind
          and len(h.state.hand) == 10, "kan group")
    h.add("tsumo", actor=0, pai="6s")
    h.add("dora", dora_marker="8s")
    h.probe().require_complete()
    return h


def rob(mode):
    kokushi = mode == "kokushi"
    tiles = ("9m 1p 9p 1s 9s E S W N P F C C" if kokushi else
             "4m 6m 1p 2p 3p 7s 8s 9s 2s 2s 2s N N")
    h = Hand(mode, tiles, 1)
    if mode == "chankan":
        h.turn(1, "5m")
        h.blocked()  # same wait without the situational yaku
        h.add("pon", actor=3, target=1, pai="5m", consumed=["5m"] * 2)
        h.add("dahai", actor=3, pai="8p", tsumogiri=False)
        h.turn(0, "1s")
        h.turn(1, "2p")
        h.turn(2, "3p")
        h.add("tsumo", actor=3, pai="?")
        h.add("kakan", actor=3, pai="5mr", consumed=["5m"] * 3)
        unknown = h.probe("ron pass")
        check("win_unknown" in unknown.reasons and not unknown.complete, "unverified kan")
    else:
        h.add("tsumo", actor=1, pai="?")
        h.add("ankan", actor=1, consumed=["1m"] * 4 if kokushi else ["5m"] * 3 + ["5mr"])
        if not kokushi:
            r = h.probe(events=Events(kan_win=True))
            check("5m" in r.waits and r.reasons == ("no_decision",) and not r.actions,
                  "ordinary ankan")
            return h
    events = Events(kan_win=True)
    moves = h.probe("ron pass", events=events).require_complete()
    win, = (a for a in moves if a.kind == "ron")
    points = score(h.state, win, events)
    if kokushi:
        check(points.yakuman and win.tile == "1m", "kokushi")
    else:
        check(points.yaku == (("抢杠", 1),) and points.red == 1 and win.tile == "0m",
              "chankan red")
    h.add("hora", actor=0, target=win.target, pai="1m" if kokushi else "5mr")
    h.add("end_kyoku")
    return h


def furiten(mode):
    h = Hand(mode, "P P P 1m 2m 3m 7s 8s 9s 3p 4p N N", 0)
    locked = mode == "riichi"
    tile = "5pr" if mode == "river" else "1s"
    h.add("tsumo", actor=0, pai=tile)
    if locked:
        moves = h.probe("riichi").require_complete()
        check(any(a.kind == "riichi" and a.tile == "1s" and a.tsumogiri
                  for a in moves), "declaration")
        h.add("reach", actor=0)
    h.add("dahai", actor=0, pai=tile, tsumogiri=True)
    if locked:
        h.add("reach_accepted", actor=0)
    h.turn(1, "2p")
    if mode == "river":
        check(h.blocked().river_furiten is True, "river")
        return h
    h.decline()
    h.turn(2, "5pr")
    r = h.blocked()
    check(r.waits == {"2p", "5p"} and r.river_furiten is False and
          r.passed is (PassedWin.RIICHI if locked else PassedWin.TEMPORARY), "missed")
    h.turn(3, "6s")
    h.turn(0, "4s")
    h.turn(1, "5p")
    if locked:
        check(h.blocked().passed is PassedWin.RIICHI, "riichi persists")
    else:
        moves = h.probe("ron pass").require_complete()
        check(any(a.kind == "ron" and a.tile == "5p" for a in moves), "clear")
    return h


def run():
    for fn, cases in ((chi, (3, 2)), (kan, ("ankan", "daiminkan", "kakan")),
                      (rob, ("chankan", "ordinary", "kokushi")),
                      (furiten, ("temporary", "riichi", "river"))):
        for case in cases:
            yield from fn(case).trace
