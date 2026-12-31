"""Independent synthetic MJAI schedules. Seat zero sees only its own draws."""
from src.rules.match import Rules

ROOM = Rules(target=30000, extra_rounds=1, bust="negative", repeat_win=True,
             repeat_draw="tenpai", repeat_abort=True, win_stop=False,
             draw_stop=False, sudden_death=True, hard_cap=True,
             final_pot="leader", tie_order=(0, 1, 2, 3))
LENGTH = {"east_only": 4, "hanchan": 8}


def scenario(match_format):
    """Three own draw windows per hand, then a public opponent tsumo settlement."""
    length = LENGTH[match_format]
    scores = [25000] * 4
    yield {"type": "start_game"}
    for index in range(length + 1):
        number = min(index, length - 1)
        dealer = number % 4
        honba = int(index == length)
        winner = dealer if index == length - 1 else (2 if dealer == 1 else 1)
        hand = "1m 3m 6m 9m 2p 4p 7p 1s 5s 8s E P C".split()
        yield dict(type="start_kyoku", bakaze="ES"[number // 4], kyoku=dealer + 1,
                   honba=honba, kyotaku=0, oya=dealer, scores=scores.copy(),
                   tehais=[hand, *[["?"] * 13 for _ in range(3)]], dora_marker="9p")
        draws = iter(("4m", "6p", "2s"))
        public = iter("N W F 9s 8p 7m 3s 2m 6s 1p 8m 4s".split())
        actor = dealer
        turns = 0
        while turns < 3 or actor != winner:
            tile = next(draws) if actor == 0 else "?"
            yield dict(type="tsumo", actor=actor, pai=tile)
            if actor == 0:
                turns += 1
                manual = turns == 1
                discard = "E" if manual else tile
            else:
                manual = False
                discard = next(public)
            yield dict(type="dahai", actor=actor, pai=discard, tsumogiri=not manual)
            actor = (actor + 1) % 4
        yield dict(type="tsumo", actor=winner, pai="?")
        deltas = [-(2000 if dealer in (winner, seat) else 1000) - honba * 100
                  for seat in range(4)]
        deltas[winner] -= sum(deltas)
        scores = [s + d for s, d in zip(scores, deltas)]
        yield dict(type="hora", actor=winner, target=winner, pai="3p", deltas=deltas)
        yield {"type": "end_kyoku"}
    yield {"type": "end_game"}
