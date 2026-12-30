# TASK-017 交接

- REVIEW，dev/task-017，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\ukeire，基线 234b56d。
- 复用 TASK-016，对外部合法舍牌与立直逐基础牌计算，按动作 ID 保留赤牌和摸切身份。已知可见牌只扣一次。未知手牌允许统计可见数，拒绝推算进张。
- 修改 src/mahjong/ukeire/__init__.py、tests/TASK-017/test_ukeire.py、reports/TASK-017/README.md、本卡与本交接。无共享接口变更请求，无其他待提交文件。
- Windows 11，Python 3.13.3。python -m unittest discover -s tests/TASK-017 -v 通过 12 项，016 与 007 回归通过 27 项。详见[报告](../../reports/TASK-017/README.md)。
- 无阻塞。合成快照仅验证本地数学，未测 Steam 实局与完整规则动作接入，未调用云端。
- 下次在上述目录先运行 git status -sb。总控验收时核对报告，接入时由 TASK-018 提供完整合法候选给 for_discards。未见数不能用作牌山实数。未合并、未推送。
