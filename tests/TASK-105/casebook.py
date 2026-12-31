"""Hand-labelled closed-hand fixtures. No rule engine calls during construction."""
from dataclasses import dataclass
from itertools import cycle

from src.domain import State
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.mahjong.scoring import Events, has_yaku
from src.rules.match import Rules

ROOM = Rules(30000, 4, "negative", True, "tenpai", True, True, True,
             True, True, "leader", (0, 1, 2, 3))
PROFILE = ActionRules("casebook", "strict", "off")
WHITE = "1m 2m 3m 4m 5m 6m 5z 5z 5z 6s 7s 2p 2p"
ORPHANS = "9m 1p 9p 1s 9s 1z 2z 3z 4z 5z 6z 7z 7z"
PAIRS = "1m 1m 4m 4m 7p 7p 9p 9p 2s 2s 6z 6z 5s"
GAP = "4m 6m 1p 2p 3p 7s 8s 9s 2s 2s 2s 4z 4z"
DRAW = "1m 2m 3m 4p 5p 6p 3p 4p 5p 6s 7s 0m 5m 9m"


@dataclass(frozen=True)
class Case:
    name: str
    source: str
    reason: str
    state: State
    window: Window
    legal: tuple[str, ...]  # all non-discard kinds, including pass
    passed: PassedWin = PassedWin.CLEAR
    shape: str = "regular"
    goal: str | None = None
    projection: tuple[int, int, str] | None = None
    errors: tuple[str, ...] = ()
    discards: tuple[str, ...] = ()  # drawn 9m is unique in these hands


def snapshot(hand, *, fmt="hanchan", wind="S", number=4, dealer=3):
    return dict(match_format=fmt, round_wind=wind, round_number=number,
                self=0, dealer=dealer, honba=0, sticks=0, scores=[25000]*4,
                hand=hand.split(), draw=None, discards=[[], [], [], []],
                melds=[[], [], [], []], riichi=[False]*4, remaining=67,
                history_complete=True, dora_indicators=["9p"], rule_profile="casebook")


def checked(data):
    # The v1 profile does not itself specify red quotas. One per suit here.
    state = State(data)
    visible = list(state.hand) + list(state.dora_indicators)
    for river in state.discards:
        for entry in river:
            if isinstance(entry, str):
                visible.append(entry)
            elif entry.get("called_by") is None:
                visible.append(entry["tile"])
    for groups in state.melds:
        for group in groups:
            visible.extend(group["consumed"])
            if "tile" in group:
                visible.append(group["tile"])
    for suit in "mps":
        if visible.count("0"+suit) > 1 or visible.count("5"+suit) > 3:
            raise ValueError("five_quota")
    return state


def evaluate(case):
    events = Events(kan_win=case.window.phase in ("ankan", "kakan"))
    return enumerate_actions(case.state, case.window, PROFILE, passed=case.passed,
                             eligible=lambda s, w, a: has_yaku(s, a, events))


def endings():
    close = [29200, 31200, 21000, 18600]
    low = [27000, 28000, 23000, 22000]
    for name, fmt, wind, n, scores, payer, goal, outcome, reason in (
        ("east-hit", "east_only", "E", 4, close, 1, "争一", (2, 1, "end"), "东四直击首位反超"),
        ("east-side", "east_only", "E", 4, close, 2, "争一", (2, 2, "end"), "旁家放铳仍居二，荣和合法"),
        ("half-east", "hanchan", "E", 4, close, 1, "争一", (2, 1, "advance"), "半庄东四进入南一"),
        ("south-hold", "hanchan", "S", 4, [29000, 32000, 28000, 11000], 2,
         "保二", (2, 2, "end"), "南四直击第三保二"),
        ("south-rise", "hanchan", "S", 4, [17900, 35000, 28000, 19100], 1,
         "避四", (4, 3, "end"), "南四收入1300超第三100点"),
        ("east-extra", "east_only", "E", 4, low, 1, "争一", (2, 1, "extend"), "无人满三万进入南一"),
        ("south-extra", "hanchan", "S", 4, low, 1, "争一", (2, 1, "extend"), "无人满三万进入西一"),
        ("west-end", "hanchan", "W", 2, [28700, 28900, 23000, 19400], 1,
         "争一", (2, 1, "end"), "西二恰达三万结束延长"),
    ):
        dealer = n - 1
        data = snapshot(WHITE, fmt=fmt, wind=wind, number=n, dealer=dealer)
        data.update(scores=scores, remaining=70-((payer-dealer) % 4 + 1))
        for i in range(69-data["remaining"]):
            data["discards"][(dealer+i) % 4].append("1s")
        data["discards"][payer].append("8s")
        yield Case(name, "TASK-055 / 白刻1300", reason, checked(data),
                   Window("discard", frozenset({"ron", "pass"}), payer, "8s"),
                   ("ron", "pass"), goal=goal, projection=outcome)


def reactions():
    for name, hand, shape, phase, tile, allowed, reason in (
        ("orphans", ORPHANS, "kokushi", "discard", "1m", True, "国士缺一万"),
        ("rob-closed", ORPHANS, "kokushi", "ankan", "1m", True, "国士可抢暗杠"),
        ("rob-denied", GAP, "regular", "ankan", "0m", False, "普通嵌张不可抢暗杠"),
        ("rob-added", GAP, "regular", "kakan", "0m", True, "无常规役，抢加杠成立"),
        ("no-yaku", GAP, "regular", "discard", "0m", False, "同嵌张普通荣和无役"),
        ("pairs-red", PAIRS, "chiitoitsu", "discard", "0s", True, "七对单骑普通五可和赤五"),
        ("pairs-river", PAIRS, "chiitoitsu", "discard", "0s", False, "自河普通五使赤五振听"),
        ("pairs-miss", PAIRS, "chiitoitsu", "discard", "6s", False, "七对单骑不和六索"),
        ("pairs-pass", PAIRS, "chiitoitsu", "discard", "0s", False, "过荣未摸牌仍临时振听"),
    ):
        data = snapshot(hand)
        rivers = data["discards"]
        rivers[3] = ["8p"]
        rivers[0] = ["5s" if name == "pairs-river" else "3s"]
        target = 1
        if name == "pairs-pass":
            rivers[1], rivers[2] = ["5s"], [tile]
            data["remaining"] = 66
            target = 2
        elif phase == "discard":
            rivers[1] = [tile]
        elif phase == "ankan":
            data["melds"][1] = [dict(kind=phase, consumed=[tile] + ["1m" if tile == "1m" else "5m"]*3)]
        else:
            rivers[3] = [dict(tile="5m", called_by=1)]
            rivers[1] = ["8p"]
            rivers[2] = ["3p"]
            rivers[3].append("7p")
            data["remaining"] = 65
            data["melds"][1] = [dict(kind=phase, consumed=["5m"]*3, tile=tile, target=3)]
        legal = ("ron", "pass") if allowed else ()
        passed = PassedWin.TEMPORARY if name == "pairs-pass" else PassedWin.CLEAR
        yield Case(name, "TASK-046 / 合成响应窗", reason, checked(data),
                   Window(phase, frozenset(legal), target, tile), legal, passed, shape,
                   errors=() if allowed else ("no_decision",))


def draws():
    for name, left, points, ready, reason in (
        ("two-ready", 64, 31000, True, "两家立直仍可追立，赤五与普通五可各自手切"),
        ("same-next", 60, 31000, True, "上一巡摸切九万，本巡再次摸九万"),
        ("wall-four", 4, 1000, True, "余四张且恰有千点可立直"),
        ("wall-three", 3, 1000, False, "余三张不足立直"),
        ("short", 64, 900, False, "不足千点不能立直"),
        ("locked", 60, 30000, False, "已立直只可摸切，不能手切赤五"),
    ):
        locked = name == "locked"
        dealer = (left-69) % 4
        data = snapshot(DRAW, dealer=dealer)
        data.update(draw="9m", remaining=left, riichi=[locked, True, True, False],
                    sticks=2+locked, scores=[points, 25000, 24000, 49000-points-1000*locked])
        pool = cycle([f"{n}{s}" for n in "12346789" for s in "mps"] + [f"{n}z" for n in range(1, 8)])
        for i in range(69-left):
            data["discards"][(dealer+i) % 4].append(next(pool))
        if name == "same-next":
            data["discards"][0][-1] = dict(tile="9m", tsumogiri=True)
        legal = ("riichi",) if ready else ()
        yield Case(name, "TASK-100 / 合成摸牌窗", reason, checked(data),
                   Window("draw", frozenset(legal)), legal,
                   discards=("9m",) if locked else tuple(sorted(set(DRAW.split()))))


def cases():
    yield from endings()
    yield from reactions()
    yield from draws()
