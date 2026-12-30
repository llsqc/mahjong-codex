# TASK-016 交接

- REVIEW，dev/task-016，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\shanten，基线 101a1b8。
- 已完成普通形、七对、国士和最低向听。固定组限制同种牌可用张数，暗杠也禁用特殊形。赤五归并计算，保留调用方原牌。未知暗手抛 ValueError。
- 本次提交含 src/mahjong/shanten/__init__.py、tests/TASK-016 下的 test_shanten.py 和 benchmark.py、reports/TASK-016/README.md、本卡与本交接。无共享接口修改请求或另留文件。
- Windows 11，Python 3.13.3 标准库。python -m unittest discover -s tests/TASK-016 -v 通过 9 项。python -m tests.TASK-016.benchmark 首次和重复结果一致。复现数据见 [报告](../../reports/TASK-016/README.md)。
- 无阻塞。仅本机合成验证，未接入真实牌局，未穷举完整牌空间。可见余量和规则合法性留给后续任务。
- 下次打开上述工作树先执行 git status -sb，复核提交和报告后由总控验收。TASK-017 可调用 calculate(舍牌后暗手, state.melds[state.self]).minimum。合并时保留 TASK-007 的 src.domain.state.MELDS 和 validate_move 依赖。未合并、未推送。
