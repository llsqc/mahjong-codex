# TASK-075 交接

- REVIEW，dev/task-075，.worktrees/webmatch，基线 5eb5d24。
- src/web/match/__init__.py 导出 Matcher，按冻结接口 feed(row, *, turn, now) 和 reset()。以完整触发、座位和前缀唯一性绑定，用 Result.require_complete() 和 match_signature 返回同编号 Reference。没有推理调用。
- 仅改上述实现、tests/TASK-075/test_match.py、reports/TASK-075/README.md、本交接和任务卡。无共享文件改动，无待提交依赖。
- Windows NT 10.0.26100，Python 3.13.3。python -m unittest discover -s tests/TASK-075 -v，合成测试 20/20。详见 [报告](../../reports/TASK-075/README.md)。未做真实联测，无本卡阻塞。
- 接口缺口：响应无触发序号、局号，重复同形触发只能保守丢弃，换局后才出现的同形迟到响应无法从内容判别。裸 reach 缺舍牌时不生成 riichi，不将以 reach 为触发的后续 dahai 追绑到旧摸牌。立直需保留 action.pai，单独的实际舍牌仍按事件推进。复用 src.replay._tile 私有转换，若总控调整回放接口请一起复测。
- 078 装配时按行传入，包括 turn=None 的先到响应。下一条事件前最多等 0.5 秒，feed 不阻塞。turn 必须保留同一快照、完整动作及绝对 deadline。取消、换源或失同步要 reset，历史不得转为实时。Guard 和 Tracker 负责连续性与局面可信性。
- 下次在 .worktrees/webmatch 先运行 git status -sb，由总控复跑本卡测试，核对范围后合并，五路整合留给 078。
