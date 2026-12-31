"""四人日麻离线舍牌练习。"""
import sys

from src.mahjong.actions import ActionRules, Window, enumerate_actions
from src.mahjong.risk import assess
from src.mahjong.ukeire import for_discards

from .snapshot import FIELDS, FORMATS, OPTIONS, InputError, load, match_format, save, snapshot, tiles

_RULES = ActionRules("manual", "strict", "off")
_SAMPLE = "12340m123p123s77z"
_COMMAND = "MahjongCodexPreview.exe" if getattr(sys, "frozen", False) else "python -m src.manual"
_HELP = f"""四人日麻 · 本地算法（离线）
无参数进入交互，--demo 查看样例，--help 查看帮助。
{_COMMAND} --hand {_SAMPLE} --draw 1z --format east_only
--hand 传入摸牌前的 13 张牌，可分组连写或用引号包住空格分隔的牌码。
--draw 单独传入 1 张摸牌。--format 可选 east_only（默认，东风战）或 hanchan（半庄战）。
m 万、p 筒、s 索，1–9 为普通牌，0m/0p/0s 为赤五。1z–7z 依次为东南西北白发中。
仅适用于自己门清、无杠、未立直的普通摸牌回合。
可选信息（座位 0 自己、1 下家、2 对家、3 上家，含空格或分隔符的值请加引号）"""
_HELP += "".join(f"\n{key} {hint}" for key, hint in FIELDS.items())
_HELP += """
chi 吃、pon 碰、daiminkan 大明杠。kakan 加杠填原来源、新增牌、原碰三张。
暗杠如 3:ankan:9999s。被鸣牌若录入牌河需单独写成 6m@2 并填对应副露。
--save "练习.json" 新建本地文件，--load "练习.json" 单独重载。
逐巡模式（仅无鸣牌、无立直、本人刚摸牌的完整单局前缀）
--turn-demo east_only 或 --turn-demo hanchan 运行合成示例。
--turn-template east_only 输出 UTF-8 JSON 模板，--turn-file "逐巡.json" 导入。
从 seq=0 配牌逐条写到本人摸牌。对手起手与摸牌用 ?，赤五用 5mr/5pr/5sr，
字牌用 E/S/W/N/P/F/C。buttons 填当前特殊动作（riichi、ankan、tsumo、pass），无则 []。
在 --turn-demo 或 --turn-file 后加 --akagi-worker "可信本机 akagi-worker.exe 路径"
才启动本机 Akagi，可另加 --timeout-ms 5000。手牌快照不能补作历史。
--turn-session 进入多轮逐巡，默认仅本地牌效。启用常驻 CPU 示例
--turn-session --akagi-worker "可信本机 akagi-worker.exe 路径" --timeout-ms 5000
输入 demo east_only、demo hanchan 或 file 逐巡.json，每轮从开局重放完整文件。
reset 释放常驻进程，下轮重新启动。q 退出。旧版 worker 请使用单次命令。"""


def _rank_discards(state, actions):
    facts = for_discards(state, actions)

    def rank(a):
        u = facts[a.id]
        return u.shanten.minimum, -u.total_unseen, a.tile.startswith("0"), not a.tsumogiri

    actions.sort(key=rank)
    return facts


def _show(state):
    result = enumerate_actions(state, Window("draw", None), _RULES)
    print(f"【本地算法 · {FORMATS[state.match_format]}】手牌 {' '.join(state.hand[:-1])} ｜ 摸牌 {state.draw}")
    print("仅比较普通舍牌。缺少完整历史和余牌信息，未填项按未知处理。"
          "不判断攻守、打点或局势，赛制和危险度不改变牌效排序。")
    if "win_unknown" in result.reasons:
        print("已构成和牌形，未核验役种与自摸资格，请先确认能否和牌。")
        return 0
    actions = [a for a in result.actions if a.kind == "discard"]
    if not actions:
        print("无法确认合法舍牌，停止建议。")
        return 1
    facts = _rank_discards(state, actions)
    best = actions[0]
    u = facts[best.id]
    mode = "摸切" if best.tsumogiri else "手切"
    print(f"建议打 {best.tile}（{mode}）。"
          "先取最低向听，再取最多进张，同效优先保留赤五、再优先摸切。")
    print(f"舍后 {u.shanten.minimum} 向听，进张 {len(u.improvements)} 种，"
          f"未见上限 {u.total_unseen} 张（扣已知可见牌，含舍牌，赤五合并）。")
    print("可降低向听的牌及未见张数", " ".join(f"{t}×{n}" for t, n in u.improvements) or "无")
    print("合法舍牌候选 ｜ 进张为未见上限 ｜ 分家危险度为估计，非放铳概率")
    dangers = {}
    for risk in assess(state, actions):
        seat = risk.actor
        known = (state.discards[seat] or state.melds[seat] or state.riichi[seat] is True
                 or risk.evidence.genbutsu)
        dangers[risk.action_id, seat] = risk.estimate.danger if known else "未知"
    for action in actions:
        u = facts[action.id]
        mode = "摸切" if action.tsumogiri else "手切"
        levels = " ｜ ".join(f"{name} {dangers[action.id, i]}"
                            for i, name in enumerate(("下家", "对家", "上家"), 1))
        print(f"{action.tile} {mode} ｜ {u.shanten.minimum} 向听 ｜ "
              f"进张 {len(u.improvements)} 种 {u.total_unseen} 张 ｜ {levels}")
    return 0


def _run(options):
    if "--load" in options:
        if len(options) != 1:
            raise InputError("--load 请单独使用。")
        options = load(options["--load"])
    path = options.pop("--save", None)
    state = snapshot(options, _RULES.profile)
    if path is not None:
        save(path, options)
        print("已保存本地牌局。")
    for key, hint in FIELDS.items():
        if key in options:
            print(hint.split("，")[0], options[key])
    return _show(state)


def _read(prompt, parse=str):
    while True:
        value = input(prompt).strip()
        if value.lower() in ("q", "quit", "exit", "退出"):
            raise EOFError
        try:
            return parse(value)
        except InputError as exc:
            print("输入错误，", exc, sep="")


def _interactive():
    print(_HELP)
    print("每轮可重新选赛制，任意提示输入 q 或 退出 即可结束。")
    try:
        while True:
            try:
                choice = _read("赛制 [1 东风战 / 2 半庄战 / A 补充与保存 / L 重载] > ",
                               lambda s: s.upper() if s.upper() in ("A", "L") else match_format(s))
                if choice == "L":
                    _run({"--load": _read("本地牌局路径 > ")})
                    continue
                extended = choice == "A"
                if extended:
                    choice = _read("赛制 [1 东风战 / 2 半庄战] > ", match_format)
                hand = _read("手牌（13 张）> ", lambda s: tiles(s, 13))
                draw = _read("摸牌（1 张）> ", lambda s: tiles(s, 1, hand)[0])
                options = {"--format": choice, "--hand": "".join(hand), "--draw": draw}
                if extended:
                    print("以下各项可直接回车跳过。")
                    for key, hint in FIELDS.items():
                        if value := _read(hint + " > "):
                            options[key] = value
                    if path := _read("保存到新文件（本地路径）> "):
                        options["--save"] = path
                _run(options)
            except InputError as exc:
                print("输入错误，", exc, sep="")
    except (EOFError, KeyboardInterrupt):
        print("\n已退出。")
        return 0


def main(argv: list[str]) -> int:
    """Return an exit code without terminating the host console."""
    streams = [sys.stdout, sys.stderr]
    if not argv or argv[0] == "--turn-session":
        streams.append(sys.stdin)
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
        return _run({"--hand": _SAMPLE, "--draw": "1z"})
    try:
        if argv[0] in ("--turn-demo", "--turn-template", "--turn-file", "--turn-session"):
            from .turns import run
            return run(argv)
        options = {}
        for key, value in zip(argv[::2], argv[1::2]):
            if key not in OPTIONS | {"--load", "--save"} or key in options:
                raise InputError("参数未知或重复。")
            if value.startswith("--") or value == "-h":
                raise InputError("请检查各参数值。")
            options[key] = value
        if len(argv) % 2:
            raise InputError("请检查各参数值。")
        return _run(options)
    except InputError as exc:
        print(f"输入错误，{exc} 可用 --help 查看用法。", file=sys.stderr)
        return 2
