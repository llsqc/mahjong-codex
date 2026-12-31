# TASK-044 双赛制模拟整局回放

状态 DONE
优先级 P0
模块 replay
依赖 TASK-008 TASK-015 TASK-018 TASK-023 TASK-027 TASK-032
工作树 simulation

## 目标
以玩家可见的合成 MJAI 事件逐巡驱动回放、记忆、局界与模拟决策。使用现有调度接口，不依赖 042。 先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/replay/simulation/ 及 tests/TASK-044/、reports/TASK-044/、本卡和 progress/handoffs/TASK-044.md。公共接口调整交由总控。

## 验收
分别覆盖东风战东四、半庄战南四，含开局到终局、连庄或延长、跨比赛清理。验证未来信息隔离、人工改选、迟到与取消，提供可复用场景与复跑命令。 仅离线非视觉验证，模拟不替代实机验收。

## 进度
第七批离线开发，独立工作树 .worktrees/simulation。
已完成双赛制合成回放，8 项测试通过，14 局 42 次模拟决策。见 [报告](../reports/TASK-044/README.md) 和 [交接](../progress/handoffs/TASK-044.md)。待总控验收。

总控离线验收通过。8 项通过，双赛制 14 局 42 次模拟决策，固定自摸窗口和合成结算。
