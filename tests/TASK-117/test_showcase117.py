"""Offline checks for the fixed corpus, independent of other batch-20 cards."""
from collections import Counter
from copy import deepcopy
import json
import unittest

from showcase117 import (Action, DECK, LEDGER, OUT, State, build, calculate,
                         encode, mj, rank, settlement)
from src.mahjong.ukeire import for_discards

CODES = {mj(t): t for t in DECK}


def unique(pairs):
    if len(dict(pairs)) != len(pairs):
        raise ValueError("duplicate")
    return dict(pairs)


def load(n):
    raw = (OUT / f"demo-{n:02}.json").read_bytes()
    return json.loads(raw.decode("utf8"), object_pairs_hook=unique)


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def replay(data, ledger):
    """Consume public events only. Use private scoring evidence for basic points."""
    es = data["events"]
    check(es[0] == dict(type="start_game", id=0) and es[-1] == dict(type="end_game"), "bounds")
    scores = [25000]*4
    index = honba = pot = 0
    phase = "between"
    openings, paths = [], []
    for seq, e in enumerate(es[1:-1], 2):
        kind = e["type"]
        a = e.get("actor")
        t = e.get("pai")
        if kind == "start_kyoku":
            dealer = turn = index%4
            check(phase == "between" and e["oya"] == dealer and e["kyoku"] == dealer+1
                  and e["bakaze"] == "ES"[index//4] and e["honba"] == honba, "calendar")
            check(e["scores"] == scores and e["kyotaku"] == pot == 0, "balance")
            check(e["tehais"][1:] == [["?"]*13]*3, "hidden")
            hand = list(e["tehais"][0])
            check(len(hand) == 13, "opening")
            openings.append(tuple(sorted(hand)))
            visible = Counter(hand+[e["dora_marker"]])
            groups, locked, path = [], set(), []
            cuts = draws = 0
            distances = [calculate([CODES[u] for u in hand]).minimum]
            phase = "draw"
        elif kind == "tsumo":
            check(phase == "draw" and a == turn, "order")
            draws += 1
            check(draws <= 70, "wall")
            if a == 0:
                check(t in CODES, "tile")
                visible[t] += 1
                hand.append(t)
            else:
                check(t == "?", "hidden")
            draw = t
            phase = "discard"
        elif kind in ("chi","pon"):
            check(phase == "draw" and a == turn == 0 and e["target"] == 3
                  and prev["type"] == "dahai" and prev["pai"] == t, "source")
            tokens = e["consumed"]
            check(len(tokens) == 2, "group")
            if kind == "pon":
                check(tokens == [t,t], "pon")
            else:
                check(sorted(tokens+[t]) == ["3m","4m","5m"], "chi")
            for tile in tokens:
                hand.remove(tile)
            groups.append(dict(kind=kind, tile=CODES[t], consumed=[CODES[u] for u in tokens], target=3))
            phase, draw = "discard", None
        elif kind == "reach":
            check(phase == "discard" and a == turn and a not in locked and draws <= 66
                  and scores[a] >= 1000, "reach")
            phase = "declare"
        elif kind == "dahai":
            check(phase in ("discard","declare") and a == turn and t in CODES, "order")
            check(a not in locked or e["tsumogiri"], "locked")
            if not a:
                check(t == draw if e["tsumogiri"] else t in (hand[:-1] if draw else hand), "discard")
                hand.remove(t)
                check(len(hand)+3*len(groups) == 13, "size")
                cuts += int(not e["tsumogiri"])
                path.append((draw,t))
                distances.append(calculate([CODES[u] for u in hand], groups).minimum)
            else:
                visible[t] += 1
            turn = (turn+1)%4
            phase = "accept" if phase == "declare" else "draw"
        elif kind == "reach_accepted":
            check(phase == "accept" and a == prev["actor"], "accept")
            scores[a] -= 1000
            pot += 1000
            locked.add(a)
            phase = "draw"
        elif kind == "hora":
            check(phase == "discard" and turn == a == e["target"] and (a or draw == t), "win")
            if not a:
                check(calculate([CODES[u] for u in hand], groups).minimum == -1, "shape")
            else:
                visible[t] += 1
            basic = ledger[seq].basic
            changes = []
            for seat in range(4):
                factor = 2 if dealer in (seat,a) else 1
                changes.append(-((basic*factor+99)//100+honba)*100)
            changes[a] += pot-sum(changes)
            check(e["deltas"] == changes, "payment")
            scores = [s+d for s,d in zip(scores, changes)]
            check(sum(scores) == 100000 and min(scores) > 0, "total")
            pot = 0
            honba = honba+1 if a == dealer else 0
            index += int(a != dealer)
            phase = "won"
        else:
            check(kind == "end_kyoku" and phase == "won" and cuts >= 3, "boundary")
            check(min(distances) < max(distances), "progress")
            paths.append(tuple(path))
            phase = "between"
        check(not visible-Counter(map(mj, DECK)), "inventory")
        prev = e
    check(phase == "between" and not honba and not pot
          and index == {"east_only":4, "hanchan":8}[data["format"]], "schedule")
    check(scores == data["final_scores"] and max(scores) >= 30000, "final")
    return openings, paths


class Showcase(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.expected = {n:build(n) for n in range(1,21)}

    def test_exact_library_and_scoring_evidence(self):
        self.assertEqual(sorted(p.name for p in OUT.iterdir()), [f"demo-{n:02}.json" for n in self.expected])
        self.assertEqual(LEDGER.read_text("utf8").splitlines(), list(settlement()))
        for n, (expected, _) in self.expected.items():
            with self.subTest(n=n):
                data = load(n)
                self.assertEqual(data["match_id"], f"demo-{n:02}")
                self.assertEqual(data["annotations"], [])
                self.assertEqual((OUT / f"demo-{n:02}.json").read_bytes(), encode(expected))

    def test_all_public_transitions_and_distinct_play(self):
        starts, paths = [], []
        for n, (_, entries) in self.expected.items():
            with self.subTest(n=n):
                d = load(n)
                self.assertEqual(d["format"], "east_only" if n in (*range(1,6),11,13,15,17,19) else "hanchan")
                self.assertEqual(d["theme"], "ordinary" if n <= 10 else
                    ["defense","meld","placement","disagreement","special"][(n-11)//2])
                a,b = replay(d, dict(entries))
                starts.extend(a)
                paths.extend(b)
        self.assertEqual((len(set(starts)),len(set(paths))), (140,140))

    def test_defense_meld_placement(self):
        for n in (11,12):
            es = load(n)["events"]
            self.assertEqual({e["actor"] for e in es[:62] if e["type"]=="reach_accepted"}, {1,2})
            self.assertEqual([es[i-1]["pai"] for i in (47,59,64)], ["N"]*3)
            self.assertEqual(es[63], dict(type="dahai", actor=0, pai="N", tsumogiri=False))
        for n,kind in [(13,"pon"), (14,"chi")]:
            self.assertEqual(load(n)["events"][18]["type"],kind)
        for n,place in [(15,3),(16,2)]:
            d = load(n)
            last = next(e for e in reversed(d["events"]) if e["type"]=="start_kyoku")
            self.assertEqual((rank(last["scores"]),rank(d["final_scores"])), (4,place))

    def test_mock_disagreement_at_draw(self):
        for n,seq,actual,alternative,totals in [(17,75,"3s","2m",(7,6)),(18,51,"3s","3m",(48,12))]:
            es = load(n)["events"]
            start = es[1]
            hand = [CODES[t] for t in start["tehais"][0]]
            rivers = [[] for _ in range(4)]
            for e in es[2:seq]:
                if e["type"] == "dahai":
                    rivers[e["actor"]].append(dict(tile=CODES[e["pai"]]))
                    if not e["actor"]:
                        hand.remove(CODES[e["pai"]])
                elif not e["actor"]:
                    hand.append(CODES[e["pai"]])
            state = State(dict(match_format=load(n)["format"], round_wind="E", round_number=1,
                honba=0, sticks=0, self=0, dealer=0, scores=start["scores"], hand=hand,
                draw=hand[-1], discards=rivers, melds=[[]]*4, dora_indicators=[CODES[start["dora_marker"]]]))
            options = [Action(dict(id=t,kind="discard",tile=t,tsumogiri=t==state.draw))
                       for t in (actual,alternative)]
            result = for_discards(state,options)
            self.assertEqual(tuple(x.total_unseen for x in result.values()),totals)
            self.assertEqual(es[seq]["pai"],actual)

    def test_special_and_restart_after_lost_draw(self):
        for n,yaku in [(19,"七对子"), (20,"国士无双")]:
            d = load(n)
            entries = dict(self.expected[n][1])
            self.assertIn(yaku,dict(entries[len(d["events"])-2].yaku))
            broken = deepcopy(d)
            del broken["events"][-4]
            with self.assertRaisesRegex(ValueError,"win"):
                replay(broken,entries)
            replay(load(n),entries)

    def test_reject_corruption(self):
        with self.assertRaisesRegex(ValueError,"duplicate"):
            json.loads('{"id":0,"id":1}', object_pairs_hook=unique)
        for seq,key,value,reason in [
            (2,"tehais",[["E"]*13]*4,"hidden"), (2,"kyoku",3,"calendar"),
            (3,"actor",2,"order"), (4,"pai","?","order"), (5,"pai","P","hidden"),
            (48,"actor",3,"accept"), (122,"deltas",[0]*4,"payment")]:
            with self.subTest(seq=seq,key=key):
                d = load(11)
                d["events"][seq-1][key] = value
                with self.assertRaisesRegex(ValueError,reason):
                    replay(d,dict(self.expected[11][1]))
