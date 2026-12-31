# TASK-043 本地性能压测

状态 DONE
优先级 P0
模块 replay
依赖 TASK-023 TASK-027 TASK-031
工作树 latency

## 目标
基于 023、027、031 写可复现的离线压测入口。分开统计本地实测与模拟推理时间，不依赖 042。 先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
benchmarks/offline/ 及 tests/TASK-043/、reports/TASK-043/、本卡和 progress/handoffs/TASK-043.md。公共接口调整交由总控。

## 验收
对照全算、预计算冷启动和命中，报告样本数、P50、最近秩 P95、超时与失败分母，核对结果等价。模拟时限和实测耗时分别报告，禁止推算实战达标率。 仅离线非视觉验证，模拟不替代实机验收。

## 进度
第七批离线开发，独立工作树 .worktrees/latency。
已完成离线入口、三路径等价检查及模拟时限验证。20/20 等价，47 项编号测试通过，待总控审核。[报告](../reports/TASK-043/README.md) · [交接](../progress/handoffs/TASK-043.md)。

总控离线验收通过。6 项通过。总控复跑 20 组全量等价，P95 全算 52.68 ms、预计算冷启动含首次查询 831.95 ms、命中 1.21 ms，非端到端耗时。
