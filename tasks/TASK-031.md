# TASK-031 后台摸牌预计算

状态 ASSIGNED
优先级 P1
模块 math
依赖 TASK-007 TASK-016 TASK-017 TASK-018
工作树 precompute

## 目标
枚举34种摸牌并区分赤五，按状态版本失效。先读 [模块设计](../modules/math.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/mahjong/cache/ 及 tests/TASK-031/、reports/TASK-031/、本卡和 progress/handoffs/TASK-031.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
全量等价，不额外调用云端。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第六批，独立工作树 .worktrees/precompute。区分赤五，处理版本失效、取消与并发，逐项对照全量重算。
