"""Hand-authored snapshots and labels. No imports from the decision engine."""
from dataclasses import dataclass


@dataclass(frozen=True)
class Case:
    name: str
    group: str
    state: dict
    payer: int | None
    allowed: tuple[str, ...]
    reason: str
    projection: tuple[int, int, str, tuple[int, ...]] | None = None
    outage: bool = False

    @property
    def decision_id(self):
        return f"{self.state['match_format']}-{self.name}/1/1"


def cases():
    for fmt, last in (("east_only", "E"), ("hanchan", "S")):
        common = dict(match_format=fmt, round_wind=last, round_number=4,
                      self=0, dealer=3, honba=0, melds=[[], [], [], []],
                      dora_indicators=["9p"], history_complete=True, rule_profile="quality")

        def draw(name, group, scores, threat, allowed, reason, red=False, outage=False):
            hand = "1m 2m 3m 4m 5m 6m 3p 4p 5p 6s 7s 5z 5z 9m".split()
            if red:
                hand[4] = "0m"
            state = dict(common, hand=hand, draw="9m", remaining=64, scores=scores,
                         sticks=int(bool(threat)), riichi=[False, bool(threat), False, False],
                         discards=[["1s"], [threat or "2s"], ["3s"], ["4s", "7z"]])
            return Case(name, group, state, None, allowed, reason, outage=outage)

        push = ("riichi:9m", "discard:9m")
        flat = [25000] * 4
        lead = [36000, 28000, 19000, 16000]
        yield draw("open", "attack", flat, None, push, "wait8")
        yield draw("press", "attack", [16000, 35000, 28000, 20000], "6s",
                   ("riichi:9m",), "wait8")
        yield draw("fold", "defense", lead, "6s", ("discard:6s",), "safe6")
        yield draw("red", "defense", lead, "5m", ("discard:0m",), "safeRed", red=True)
        yield draw("narrow", "hold", [31000, 30000, 21000, 17000], "6s",
                   ("discard:6s",), "safe6")
        yield draw("missing", "control", flat, None, push, "wait8", outage=True)

        def ron(name, group, scores, payer, allowed, projection, wind=last):
            rivers = [["1s"], ["8s"], [], ["7z"]]
            if payer == 2:
                rivers[1:3] = [["3s"], ["8s"]]
            state = dict(common, round_wind=wind, scores=scores, draw=None,
                         hand="1m 2m 3m 4m 5m 6m 5z 5z 5z 6s 7s 2p 2p".split(),
                         remaining=68-payer, riichi=[False]*4, sticks=0, discards=rivers)
            return Case(name, group, state, payer, (allowed,), "income1300", projection)

        close = [29200, 31200, 21000, 18600]
        direct = (30500, 29900, 21000, 18600)
        yield ron("direct", "comeback", close, 1, "ron", (2, 1, "end", direct))
        yield ron("indirect", "comeback", close, 2, "pass",
                  (2, 2, "end", (30500, 31200, 19700, 18600)))
        yield ron("bank", "hold", [32000, 31000, 21000, 16000], 1, "ron",
                  (1, 1, "end", (33300, 29700, 21000, 16000)))
        yield ron("extra", "ending", [27000, 28000, 23000, 22000], 1, "ron",
                  (2, 1, "extend", (28300, 26700, 23000, 22000)))
        yield ron("east4", "ending", [30000, 31000, 21000, 18000], 1, "ron",
                  (2, 1, "end" if fmt == "east_only" else "advance", (31300, 29700, 21000, 18000)), wind="E")


# Exact evidence rubric for the benchmark's fixed vocabulary, independent of collect/verify.
REASONS = {
    "wait8": "舍牌后向听数为0，改善牌中未见8张（含他家暗手等）。",
    "safe6": "舍6s，同种牌已知可见2张（含手牌）。对座位1（已立直）现物（该家曾舍同种牌）。",
    "safeRed": "舍0m，同种牌已知可见2张（含手牌）。对座位1（已立直）现物（该家曾舍同种牌）。",
    "income1300": "单家和牌收入1300点（不含供托）。",
}
