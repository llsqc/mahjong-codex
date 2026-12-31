"""Offline partial MJAI examples. Run as a module from the repository root."""
import json
from pathlib import Path

from src.mahjong.actions import PassedWin
from src.mahjong.scoring import Events, score
from src.replay import Replay
from src.replay.simulation.melds import Hand, check
from src.state.memory import StrategyMemory
from src.web.state import Tracker

ROOT = Path(__file__).with_name("partial")


def replay(name, fmt, events):
    tracker = Tracker(name, fmt)
    for seq, event in enumerate(events, 1):
        tracker.feed(dict(kind="mjai_event", epoch=1, seq=seq, live=True, seen=seq,
                          data=dict(kind="mjai_event", event=event)))


class Clip(Hand):
    """Reuse 046's prefix projection and rule probes with a format-aware opening."""
    def __init__(self, fmt, topic, title, dealer, tiles, scores=None):
        name = ("east-" if fmt == "east_only" else "south-") + topic
        self.replay = Replay(name, 0, fmt)
        self.memory = StrategyMemory(name)
        self.passed = PassedWin.CLEAR
        self.trace = []
        start = dict(type="start_game", id=0)
        self.replay.append(start)
        self.record = dict(partial=True, clip_id=name, format=fmt, title=title,
                           events=[start], checkpoints=[])
        self.add("start_kyoku", bakaze="E" if fmt == "east_only" else "S",
                 kyoku=dealer+1, oya=dealer, honba=0, kyotaku=0,
                 scores=scores or [25000]*4, dora_marker="9p",
                 tehais=[tiles.split()] + [["?"]*13 for _ in range(3)])

    def add(self, kind, **fields):
        super().add(kind, **fields)
        self.record["events"].append(dict(type=kind, **fields))

    def point(self, expected, text, *, kan=False):
        buttons = " ".join(k for k in expected.split() if k != "discard")
        result = self.probe(buttons, events=Events(kan_win=kan))
        if expected:
            moves = result.require_complete()
            check({a.kind for a in moves} == set(expected.split()), text)
        else:
            check(not result.actions and result.reasons == ("no_decision",), text)
        self.record["checkpoints"].append(dict(seq=len(self.record["events"]),
                                              expected=expected.split(), text=text))
        return result


def clips(fmt):
    south = fmt == "hanchan"
    filler = "1p 4p 8p 2s 6s 9s E S W N"
    safe = "S" if south else "W"
    h = Clip(fmt, "pressure", "两家立直后的共同现物", 1, "2m 4m 8m "+filler)
    for seat in (1, 2):
        h.add("tsumo", actor=seat, pai="?")
        h.add("reach", actor=seat)
        h.add("dahai", actor=seat, pai=safe, tsumogiri=False)
        h.add("reach_accepted", actor=seat)
    h.turn(3, "7p")
    h.add("tsumo", actor=0, pai="3s" if south else "7s")
    r = h.point("discard", f"两家都打过{safe}，可手切该风牌。仍须考虑第三家。")
    check(all(h.state.riichi[1:3]) and any(a.tile == ("2z" if south else "3z")
          and not a.tsumogiri for a in r.actions), "safe discard")
    yield h

    suit = "s" if south else "m"
    a, b, c, d = [str(i)+suit for i in range(4, 8)]
    tiles = f"{a} {b}r {b} {c} {d} 1p 3p 8p E S W N C"
    h = Clip(fmt, "chi", "赤五吃牌与筋食替", 3, tiles)
    h.turn(3, a)
    moves = h.point("chi pass", f"上家打出{a}，可选赤五或普通五吃牌。").actions
    check({tuple(sorted(m.consumed)) for m in moves if m.kind == "chi"} ==
          {("0"+suit, c), (b, c)}, "red choice")
    h.add("chi", actor=0, target=3, pai=a, consumed=[b+"r", c])
    moves = h.point("discard", f"吃后禁止打{a}或{d}，普通五仍在手中。").actions
    legal = {m.tile for m in moves}
    check(not legal.intersection([a, d]) and b in legal and "0"+suit not in legal, "swap")
    yield h

    h = Clip(fmt, "seat", "对家来牌不能吃", 2, tiles)
    h.turn(2, a)
    h.point("", f"同样的{a}来自对家，顺子齐备也不能吃。")
    yield h

    honor = "F" if south else "P"
    h = Clip(fmt, "pon", "役牌碰后选打", 1, f"{honor} {honor} 8m "+filler)
    h.turn(1, honor)
    h.point("pon pass", f"下家打出{honor}，对子可碰，少一张不能大明杠。")
    h.add("pon", actor=0, target=1, pai=honor, consumed=[honor]*2)
    h.point("discard", "碰后直接手切，中间没有摸牌。")
    yield h

    h = Clip(fmt, "kan", "杠后补摸", 0 if south else 2, "5m 5m 5m "+filler)
    if south:
        h.add("tsumo", actor=0, pai="5mr")
        h.point("discard ankan", "摸赤五凑齐四张，可暗杠。")
        h.add("ankan", actor=0, consumed=["5m"]*3+["5mr"])
    else:
        h.turn(2, "5mr")
        h.point("pon daiminkan pass", "对家打赤五，可碰或大明杠。")
        h.add("daiminkan", actor=0, target=2, pai="5mr", consumed=["5m"]*3)
    h.add("dora", dora_marker="8s")
    h.add("tsumo", actor=0, pai="3p")
    h.point("discard", "杠宝指示牌公开后补摸，手中十一张可选打。", kan=True)
    check(len(h.state.hand) == 11 and len(h.state.dora_indicators) == 2, "replacement")
    yield h

    h = Clip(fmt, "pass", "立直后过荣" if south else "临时振听解除", 0,
             "F F F 2m 3m 4m 6s 7s 8s 6p 7p W W")
    h.add("tsumo", actor=0, pai="1s")
    if south:
        moves = h.point("discard riichi", "摸切一索立直，听五筒和八筒。").actions
        check(any(m.kind == "riichi" and m.tsumogiri for m in moves), "reach")
        h.add("reach", actor=0)
    h.add("dahai", actor=0, pai="1s", tsumogiri=True)
    if south:
        h.add("reach_accepted", actor=0)
    h.turn(1, "8p")
    h.point("ron pass", "八筒能荣和，演示选择过荣。")
    h.decline()
    h.turn(2, "5pr")
    r = h.point("", "同巡赤五筒也是和牌，过荣后不能再荣和。")
    check(r.waits == {"5p", "8p"} and r.river_furiten is False, "waits")
    h.turn(3, "1p")
    h.turn(0, "9s")
    h.turn(1, "5p")
    if south:
        h.point("", "立直过荣跨巡仍振听。")
    else:
        h.point("ron pass", "本人摸牌后临时振听解除，五筒可荣。")
    yield h

    single = "5s" if south else "5p"
    h = Clip(fmt, "pairs", "七对单骑与赤五", 1,
             "2m 2m 8m 8m 3p 3p 7s 7s N N C C "+single)
    h.turn(1, "6"+single[1])
    h.point("", "六不能补成第七对。")
    h.turn(2, single+"r")
    moves = h.point("ron pass", "赤五与普通五成对，七对可荣和。").actions
    points = score(h.state, next(m for m in moves if m.kind == "ron"), Events())
    check(points.fu == 25 and points.red == 1, "seven pairs")
    yield h

    missing, pair = ("9s", "E") if south else ("1m", "C")
    orphans = "1m 9m 1p 9p 1s 9s E S W N P F C".split()
    orphans.remove(missing)
    h = Clip(fmt, "orphans", "国士无双抢暗杠", 2, " ".join(orphans+[pair]))
    h.add("tsumo", actor=2, pai="?")
    h.add("ankan", actor=2, consumed=[missing]*4)
    moves = h.point("ron pass", f"缺{missing}，国士可抢对家暗杠。", kan=True).actions
    check(score(h.state, next(m for m in moves if m.kind == "ron"),
                Events(kan_win=True)).yakuman, "orphans")
    yield h

    scores = [18100, 34000, 28700, 19200] if south else [29900, 20000, 18100, 32000]
    h = Clip(fmt, "placement", "南四避四" if south else "东四直击争一", 3,
             "P P P 2m 3m 4m 4s 5s 6s 3p 4p N N", scores)
    h.turn(3, "2p")
    moves = h.point("chi ron pass", "直击庄家得1300点，"+("第四升第三。" if south else "第二升第一。")).actions
    delta = score(h.state, next(m for m in moves if m.kind == "ron"), Events()).deltas
    after = [x+y for x, y in zip(scores, delta)]
    ranks = [1+sum(x > s[0] for x in s) for s in (scores, after)]
    check(delta == (1300, 0, 0, -1300) and ranks == ([4, 3] if south else [2, 1]), "rank")
    yield h


def library():
    index = []
    for fmt in ("east_only", "hanchan"):
        for hand in clips(fmt):
            record = hand.record
            name = record["clip_id"]
            replay(name, fmt, record["events"])
            index.append(dict(clip_id=name, format=fmt, title=record["title"],
                              file=name+".json", triggers=[p["seq"] for p in record["checkpoints"]]))
            yield name+".json", record
    yield "index.json", dict(partial=True, clips=index)


if __name__ == "__main__":
    for filename, obj in list(library()):
        (ROOT/filename).write_text(json.dumps(obj, ensure_ascii=False, indent=2)+"\n",
                                   encoding="utf-8", newline="\n")
