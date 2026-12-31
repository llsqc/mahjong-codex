# TASK-023 深度模式调度

状态 REVIEW
优先级 P0
模块 decision
依赖 TASK-017 TASK-019 TASK-020 TASK-021 TASK-022
工作树 scheduler

## 目标
合并本地事实与 Akagi 后一次请求，按单调时钟兜底。先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/decision/ 及 tests/TASK-023/、reports/TASK-023/、本卡和 progress/handoffs/TASK-023.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
虚拟时钟覆盖短时、超时、缺少参考、取消、改选和终态不可覆盖。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第六批，独立工作树 .worktrees/scheduler。接入 021、022 真实接口，模拟推理服务。用单调时钟控制 4.5 秒兜底和 5 秒总预算，服从更短期限。覆盖缺失参考、取消、迟到及唯一终态，为 024 留出核验接口。

已实现并行采集、单次请求、短时及截止兜底、原子终态和核验回调。TASK-023 离线测试 23 项通过。真实服务和视觉链路未测。见[报告](../reports/TASK-023/README.md)与[交接](../progress/handoffs/TASK-023.md)。
