# TASK-040 逐巡对照复盘

状态 TODO
优先级 P2
模块 replay
依赖 TASK-039
工作树 -

## 目标
对比历史操作、模型与提示词版本。先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/replay/compare/ 及 tests/TASK-040/、reports/TASK-040/、本卡和 progress/handoffs/TASK-040.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
隐藏未来数据，结果不用于推断反事实胜率。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
