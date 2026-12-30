# TASK-023 深度模式调度

状态 TODO
优先级 P0
模块 decision
依赖 TASK-017 TASK-019 TASK-020 TASK-021 TASK-022
工作树 -

## 目标
合并本地事实与 Akagi 后一次请求，按单调时钟兜底。先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/decision/ 及 tests/TASK-023/、reports/TASK-023/、本卡和 progress/handoffs/TASK-023.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
虚拟时钟覆盖短时、超时、缺少参考、取消、改选和终态不可覆盖。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
