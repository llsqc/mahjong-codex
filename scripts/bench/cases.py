"""Synthetic dealer openings only. No external game or image inputs."""
import base64
import json
import random
import subprocess

from src.domain import Action, Request, match_signature
from src.mahjong.shanten import calculate
from src.replay import Replay


def sample(i):
    rng = random.Random(9000 + i)
    tiles = [f"{n}{s}" for s in "mps" for n in range(1, 10)] + list("ESWNPFC")
    fmt = "east_only" if i % 2 == 0 else "hanchan"
    while True:
        hand = rng.sample(tiles, 14)
        if sum(t[0] in "19ESWNPFC" for t in hand) >= 9:
            continue
        events = [
            dict(type="start_game", names=list("abcd")),
            dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0,
                 dora_marker=rng.choice(tiles), honba=0, kyotaku=0, scores=[25000]*4,
                 tehais=[sorted(hand[:13], key=tiles.index)] + [["?"]*13 for _ in range(3)]),
            dict(type="tsumo", actor=0, pai=hand[-1]),
        ]
        prefix = list(Replay(f"bench{i:02}", 0, fmt).play(events))[-1]
        state = prefix.opening.to_dict()
        state["draw"] = prefix.events[0].payload["tile"]
        state["hand"].append(state["draw"])
        if calculate(state["hand"]).minimum > 0:
            return prefix.decision_id, events, state


def requests(count):
    batch = [sample(i) for i in range(count)]
    lines = "".join(json.dumps(dict(id=k, events=e)) + "\n" for k, e, _ in batch)
    proc = subprocess.run(["scratch/bench-target/debug/akagi-probe.exe"], input=lines,
                          capture_output=True, text=True, check=True, timeout=30)
    for (key, _, state), line in zip(batch, proc.stdout.splitlines(), strict=True):
        result = json.loads(line)
        if result["id"] != key:
            raise ValueError("stale reference")
        actions = [Action(dict(id=chr(65+j), kind="discard", tile=t, tsumogiri=j == 13))
                   for j, t in enumerate(state["hand"])]
        ranked = [match_signature(sig, actions).id for sig in result["ranked"]]
        yield Request(dict(schema_version=1, decision_id=key, mode="deep", play_style="balanced",
                           state=state, actions=[a.to_dict() for a in actions],
                           facts=dict(f1=dict(text="庄家首巡，未副露", actor=0,
                                              precision="exact", action_id=None)),
                           akagi=dict(decision_id=key, action_id=ranked[0], ranked=ranked))), result["us"]


def table(state):
    import cv2
    import numpy as np

    img = np.full((520, 1024, 3), (64, 88, 14), np.uint8)

    def label(x, y, text, scale=.7, color=(239, 245, 240)):
        cv2.putText(img, text, (x, y), cv2.FONT_HERSHEY_SIMPLEX, scale, color, 2, cv2.LINE_AA)

    for x, y, dx, dy in [(312, 12, 31, 0), (12, 28, 0, 27), (968, 28, 0, 27)]:
        for _ in range(13):
            cv2.rectangle(img, (x, y), (x+(27 if dx else 42), y+(41 if dx else 23)),
                          (49, 165, 224), -1)
            x, y = x+dx, y+dy
    label(425, 89, "WEST  25000")
    label(82, 215, "NORTH  25000")
    label(757, 215, "SOUTH  25000")
    cv2.rectangle(img, (306, 127), (718, 294), (46, 39, 20), -1)
    label(340, 166, "EAST 1    /    "+state.match_format.upper())
    label(340, 204, "HONBA 0     STICKS 0")
    label(340, 250, "DORA INDICATOR   "+state.dora_indicators[0], .8, (70, 213, 255))
    label(380, 351, "YOU   EAST   25000")
    label(937, 378, "DRAW", .55)
    for i, tile in enumerate(state.hand):
        x = 21 + 69*i + 24*(i == 13)
        cv2.rectangle(img, (x, 390), (x+62, 474), (231, 244, 245), -1)
        label(x+6, 445, tile, 1.0, (45, 44, 24))
        label(x+22, 505, chr(65+i))
    ok, png = cv2.imencode(".png", img)
    if not ok:
        raise ValueError("png")
    return "data:image/png;base64," + base64.b64encode(png).decode()


def payload(req, route):
    data = req.to_dict()
    if route == "image":
        del data["state"], data["actions"]
    instructions = ("合成四人日麻。A至N依次为手牌从左至右的舍牌动作，N为摸切。"
                    "参考同编号Akagi排序后独立选择，引用已有事实编号，中文理由40字以内。")
    inputs = [dict(type="text", text=instructions + json.dumps(data, ensure_ascii=False))]
    if route == "image":
        inputs.append(dict(type="image", url=table(req.state)))
    props = dict(decision_id=dict(type="string", enum=[req.decision_id]),
                 action_id=dict(type="string", enum=[a.id for a in req.actions]),
                 fact_ids=dict(type="array", items=dict(type="string", enum=list(req.facts))),
                 reason=dict(type="string"))
    return inputs, dict(type="object", properties=props, required=list(props), additionalProperties=False)
