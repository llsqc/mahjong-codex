# TASK-044 交接

- REVIEW，dev/task-044，.worktrees/simulation，基线 1d1ea44。仅本地提交，待总控验收。
- src/replay/simulation/ 提供双赛制生成器、可见前缀回放、模拟调度与聚合入口。另改 tests/TASK-044/test_simulation.py、reports/TASK-044/README.md、任务卡和本交接。无共享接口请求，无计划外文件。
- Windows 11、Python 3.13.3。8 项离线测试通过，14 局 42 次机会，迟到兜底与取消各 2 次。详见[报告与复跑命令](../../reports/TASK-044/README.md)。
- 未测真实服务、游戏及全部视觉捕获路径。仅固定自摸决策窗口与合成支付，未测多线程竞态。无本卡阻塞。
- 下次在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\simulation 先运行 git status -sb，再按报告复跑两条离线命令。
- 总控可独立验收，无 TASK-042 依赖。若调度器调整 _reference 签名，需同步检查本卡 LocalScheduler。模拟指标与真实结果分开。
