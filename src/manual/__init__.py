"""四人日麻离线舍牌练习。"""
import re
import sys
from collections import Counter

from src.domain import State, Tile
from src.mahjong.actions import ActionRules, Window, enumerate_actions
from src.mahjong.ukeire import for_discards

_FORMATS = {"east_only": "东风战", "hanchan": "半庄战"}
_RULES = ActionRules("manual", "strict", "off")
_SAMPLE = "12340m123p123s77z"
_COMMAND = "MahjongCodexPreview.exe" if getattr(sys, "frozen", False) else "python -m src.manual"
_HELP = f"""四人日麻 · 本地算法（离线）
无参数进入交互，--demo 查看样例，--help 查看帮助。
{_COMMAND} --hand {_SAMPLE} --draw 1z --format east_only
--hand 传入摸牌前的 13 张牌，可分组连写或用引号包住空格分隔的牌码。
--draw 单独传入 1 张摸牌。--format 可选 east_only（默认，东风战）或 hanchan（半庄战）。
m 万、p 筒、s 索，1–9 为普通牌，0m/0p/0s 为赤五。1z–7z 依次为东南西北白发中。
仅适用于门清、无杠、未立直的普通摸牌回合。"""


class _InputError(ValueError):
    pass


def _tiles(text, count, hand=()):
    tiles = []
    for chunk in text.lower().split():
        if not re.fullmatch(r"(?:[0-9]+[mps]|[1-7]+z)+", chunk):
            raise _InputError("牌码无效，请检查花色、数字及字牌范围。")
        for ranks, suit in re.findall(r"([0-9]+)([mpsz])", chunk):
            tiles.extend(rank + suit for rank in ranks)
    if len(tiles) != count:
        name = "手牌" if count == 13 else "摸牌"
        raise _InputError(f"{name}应为 {count} 张，实际 {len(tiles)} 张。")
    if any(n > 4 for n in Counter(Tile(t).base for t in (*hand, *tiles)).values()):
        raise _InputError("同种牌不能超过四张，赤五与普通五合计。")
    return tiles


def _show(fmt, hand, draw):
    state = State(dict(
        match_format=fmt, round_wind=None, round_number=None, honba=None, sticks=None,
        self=0, dealer=None, scores=[None] * 4, hand=[*hand, draw], draw=draw,
        discards=[[], [], [], []], melds=[[], [], [], []], dora_indicators=[],
        rule_profile=_RULES.profile, riichi=[False, None, None, None],
        history_complete=False, remaining=None,
    ))
    # Unknown buttons and history preclude a full decision. Only compare ordinary discards.
    result = enumerate_actions(state, Window("draw", None), _RULES)
    print(f"【本地算法 · {_FORMATS[fmt]}】手牌 {' '.join(hand)} ｜ 摸牌 {draw}")
    print("仅比较门清无杠、未立直时的普通舍牌。缺少牌河、宝牌、余牌和分数，"
          "不判断攻守、打点或局势，赛制不改变牌效排序。")
    if "win_unknown" in result.reasons:
        print("已构成和牌形，未核验役种与自摸资格，请先确认能否和牌。")
        return 0
    actions = [a for a in result.actions if a.kind == "discard"]
    if not actions:
        print("无法确认合法舍牌，停止建议。")
        return 1
    facts = for_discards(state, actions)

    def rank(a):
        u = facts[a.id]
        return u.shanten.minimum, -u.total_unseen, a.tile.startswith("0"), not a.tsumogiri

    best = min(actions, key=rank)
    u = facts[best.id]
    mode = "摸切" if best.tsumogiri else "手切"
    print(f"建议打 {best.tile}（{mode}）。"
          "先取最低向听，再取最多进张，同效优先保留赤五、再优先摸切。")
    print(f"舍后 {u.shanten.minimum} 向听，进张 {len(u.improvements)} 种，"
          f"未见上限 {u.total_unseen} 张（只扣已输入的 14 张，含舍牌，赤五合并）。")
    print("可降低向听的牌及未见张数", " ".join(f"{t}×{n}" for t, n in u.improvements) or "无")
    return 0


def _format(value):
    for index, (key, label) in enumerate(_FORMATS.items(), 1):
        if value in (str(index), key, label):
            return key
    raise _InputError("请选择 1 东风战或 2 半庄战。")


def _read(prompt, parse):
    while True:
        value = input(prompt).strip()
        if value.lower() in ("q", "quit", "exit", "退出"):
            raise EOFError
        try:
            return parse(value)
        except _InputError as exc:
            print("输入错误，", exc, sep="")


def _interactive():
    print(_HELP)
    print("每轮可重新选赛制，任意提示输入 q 或 退出 即可结束。")
    try:
        while True:
            fmt = _read("赛制 [1 东风战 / 2 半庄战] > ", _format)
            hand = _read("手牌（13 张）> ", lambda s: _tiles(s, 13))
            draw = _read("摸牌（1 张）> ", lambda s: _tiles(s, 1, hand)[0])
            _show(fmt, hand, draw)
    except (EOFError, KeyboardInterrupt):
        print("\n已退出。")
        return 0


def main(argv: list[str]) -> int:
    """Return an exit code without terminating the host console."""
    streams = (sys.stdout, sys.stderr) if argv else (sys.stdout, sys.stdin)
    for stream in streams:
        if hasattr(stream, "reconfigure") and stream.encoding != "utf-8":
            stream.reconfigure(encoding="utf-8")
    if not argv:
        return _interactive()
    if argv in (["--help"], ["-h"]):
        print(_HELP)
        return 0
    if argv == ["--demo"]:
        print("合成样例")
        return _show("east_only", _tiles(_SAMPLE, 13), "1z")
    try:
        options = {}
        for key, value in zip(argv[::2], argv[1::2]):
            if key not in ("--hand", "--draw", "--format") or key in options:
                raise _InputError("参数未知或重复。")
            options[key] = value
        if len(argv) % 2 or not {"--hand", "--draw"} <= options.keys():
            raise _InputError("请同时提供 --hand 和 --draw，并检查各参数值。")
        hand = _tiles(options["--hand"], 13)
        return _show(_format(options.get("--format", "east_only")),
                     hand, _tiles(options["--draw"], 1, hand)[0])
    except _InputError as exc:
        print(f"输入错误，{exc} 可用 --help 查看用法。", file=sys.stderr)
        return 2
