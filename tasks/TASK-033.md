# TASK-033 顺位收益计算

状态 ASSIGNED
优先级 P1
模块 math
依赖 TASK-007 TASK-015 TASK-019
工作树 rank

## 目标
计算逆转、直击、自摸及守位门槛。先读 [模块设计](../modules/math.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/mahjong/rank/ 及 tests/TASK-033/、reports/TASK-033/、本卡和 progress/handoffs/TASK-033.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
规则样例验证同分、延长和庄闲。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第六批，独立工作树 .worktrees/rank。覆盖东四、南四、同分、延长与庄闲。复用计分结果，避免重复计入供托和本场。
