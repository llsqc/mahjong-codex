# TASK-097 交接

- REVIEW，dev/task-097，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-perf，基线 c74c5f4。本卡提交用 `git log -1 --oneline -- tasks/TASK-097.md` 定位。
- 仅 migration/bench、tests/TASK-097、reports/TASK-097、本卡和交接。独立控制台无外部包，本卡 xUnit 沿用集中版本，两个自有锁。无共享工程、现有锁、看板、生产代码或接口变更，无待补交文件。
- 在上述目录先 `git status -sb`，按[报告](../../reports/TASK-097/README.md)进入 dotnet 锁定离线还原、Release 限定测试和快速复验。保留本树 scratch/demo-v1。测试 3/3，快速 3/3，正式 30 对差异 0、失败 0，两种来源非图形状态各 30/30，演示 5 遍各 1498 巡。原始统计见报告同目录 results.json。
- C# 首轮全链、峰值工作集与演示首载需复审，预热优势受轮询影响。正式包大小和候选进程交 098 再验。未测窗口、采集、真实来源、网络、真实推理、账号额度、全局回归和发布。无本卡阻塞，未启用真实入口。请迁移子总控复验后决定合并及下一卡。
