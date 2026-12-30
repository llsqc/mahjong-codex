# TASK-041 离线训练与错题集

状态 TODO
优先级 P3
模块 replay
依赖 TASK-040
工作树 -

## 目标
按分歧、攻防和改选筛选题目，作答后揭示。先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/training/ 及 tests/TASK-041/、reports/TASK-041/、本卡和 progress/handoffs/TASK-041.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
断网完整训练，不自动请求 Codex。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
