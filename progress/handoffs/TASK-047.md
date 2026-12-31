# TASK-047 交接

- REVIEW，dev/task-047，.worktrees/reasons，基线 c5bfafa。无阻塞，待总控验收。
- src/decision/verify/__init__.py 保留 verify(request, answer) 接口。舍牌和立直仅组合本动作、可从快照复算的牌效与防守引用。超长或证据不足取完整短句，无可靠事实返回 None，由原调度器兜底。
- 同次提交 tests/TASK-047/test_strategy.py、reports/TASK-047/README.md、本交接和任务卡。无其他待提交文件、公共接口或依赖变更请求。
- 在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\reasons 先运行 `git status -sb`，再按[报告](../../reports/TASK-047/README.md)运行 047、024、042。Windows 11，Python 3.13.3，合成牌局与模拟双端，37 项通过。
- 未测实机时延、线上及游戏相关流程，后续须用户恢复授权。回调没有事件前缀，立直后过牌单独支持的现物会降级。收入沿用本地计分来源。
- 总控验收时沿用 Offline(..., verify=verify)，重点复核同动作双引用与单句回退。未改默认调度或其他工作树。
