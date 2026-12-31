"""Offline preview console. No settings or services are activated here."""
import sys
from importlib import import_module
from importlib.util import find_spec


def check_local():
    from src.decision.facts import collect
    from src.decision.verify import verify
    from src.domain import Action, Answer, Request, State
    from src.mahjong.ukeire import for_discards

    state = State(dict(
        match_format="east_only", round_wind="E", round_number=1, honba=0,
        sticks=0, self=0, dealer=0, scores=[25000] * 4,
        hand="1m 2m 3m 4m 0m 6m 3p 4p 5p 6s 7s 5z 5z 9m".split(),
        draw="9m", discards=[[], ["9m"], [], []], melds=[[], [], [], []],
        riichi=[False, True, False, False], dora_indicators=["2p"],
    ))
    action = Action(dict(id="a", kind="discard", tile="9m", tsumogiri=True))
    effect = for_discards(state, [action])["a"]
    if effect.shanten.minimum != 0 or effect.improvements != (("5s", 4), ("8s", 4)):
        raise ValueError("ukeire")

    # Single candidate with synthetic reference and answer, no service calls.
    decision = "synthetic/1/1"
    request = Request(dict(
        schema_version=1, decision_id=decision, mode="deep", state=state.to_dict(),
        actions=[action.to_dict()], facts=collect(state, [action], (), None),
        akagi=dict(decision_id=decision, action_id="a", ranked=["a"]),
    ))
    answer = Answer(dict(decision_id=decision, action_id="a",
                         fact_ids=["ukeire.a", "defense.1.a"], reason="模拟错误99张"))
    checked = verify(request, answer)
    if (not checked or checked.fact_ids != answer.fact_ids
            or "未见8张" not in checked.reason or "现物（" not in checked.reason
            or "99" in checked.reason):
        raise ValueError("verify")
    return checked.reason


def main(argv):
    if argv == ["--self-test"]:
        try:
            for name in ("src.manual", "src.settings"):
                print(name, "已包含" if find_spec(name) else "未包含")
            reason = check_local()
        except Exception as error:
            print("离线自检失败", type(error).__name__, file=sys.stderr)
            return 1
        print("离线自检通过（合成牌局）", reason)
        return 0

    if find_spec("src.manual") is None:
        print("当前为预打包版本，未包含手动输入模块，请使用 --self-test。", file=sys.stderr)
        return 2
    return import_module("src.manual").main(argv)


if __name__ == "__main__":
    for stream in (sys.stdin, sys.stdout, sys.stderr):
        if stream is not None:
            stream.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
