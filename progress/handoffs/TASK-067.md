# TASK-067 交接

- REVIEW，dev/task-067，.worktrees/pipeline，基线 200d4ce。
- src/decision/pipeline/ 提供双赛制合成入口。run_case 注入单次参考和可选 SearchPool，调用方管理池与版本。沿用 063 的 _RULES 和 _local，后续若上游变更需同步核对。无共享接口修改请求。
- 仅修改上述模块、tests/TASK-067/test_pipeline.py、reports/TASK-067/README.md、本卡和本交接。运行输出在忽略的 scratch/TASK-067/，无需合并。
- Windows 11、Python 3.13.3，真实本机 021 单次 CPU，Codex 和玩家模拟。搜索开关两遍各 8/8，067、060、056 共 18 项通过。完整命令、耗时及限制见 [报告](../../reports/TASK-067/README.md)。
- 无阻塞。虚拟故障时间不可计入实测延迟。搜索不参与决策，未评估搜索质量。未测云端、额度、常驻、游戏及视觉。
- 总控在 .worktrees/pipeline 先运行 git status -sb，再按报告复跑。仅验收本卡路径，无同批依赖。主树复跑须调整 worker 路径，不打包程序和权重。
