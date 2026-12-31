# TASK-097 · 217 后交接

- REVIEW，dev/task-097，cs-perf，派单 efc7e57，合并 ead3de1 保留 fca97b8。开发 SHA 取 git rev-parse dev/task-097。仅卡内改动，未改生产代码和依赖。
- [复跑步骤、对照和未验项](../../reports/TASK-097/after-217.md)。开发树 Release 5/5、30 对无差异、两来源状态各 30/30，旧播放器 5/5。正式主页 6 个进程冷暖各一次，每遍 20 场 140 局 1498 窗口，12/12。原始统计和新结果分开存档。
- 重点复核启动和内存。正式主页首巡数据冷进程 P95 5696 ms，主要是加载与索引重建。C# 冷轮全链和峰值高于 Python。只验证离线模拟，无窗口、真实游戏、日志、账号、云端、全局测试、发布或推送。不推进 098。

## 原交接存档 fca97b8

# TASK-097 交接

- REVIEW，dev/task-097，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-perf，基线 c74c5f4。本卡提交用 `git log -1 --oneline -- tasks/TASK-097.md` 定位。
- 仅 migration/bench、tests/TASK-097、reports/TASK-097、本卡和交接。独立控制台无外部包，本卡 xUnit 沿用集中版本，两个自有锁。无共享工程、现有锁、看板、生产代码或接口变更，无待补交文件。
- 在上述目录先 `git status -sb`，按[报告](../../reports/TASK-097/README.md)进入 dotnet 锁定离线还原、Release 限定测试和快速复验。保留本树 scratch/demo-v1。测试 3/3，快速 3/3，正式 30 对差异 0、失败 0，两种来源非图形状态各 30/30，演示 5 遍各 1498 巡。原始统计见报告同目录 results.json。
- C# 首轮全链、峰值工作集与演示首载需复审，预热优势受轮询影响。正式包大小和候选进程交 098 再验。未测窗口、采集、真实来源、网络、真实推理、账号额度、全局回归和发布。无本卡阻塞，未启用真实入口。请迁移子总控复验后决定合并及下一卡。
