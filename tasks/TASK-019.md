# TASK-019 番符点数与役种

状态 TODO
优先级 P0
模块 math
依赖 TASK-007 TASK-015
工作树 -

## 目标
实现终局计分与未完成牌型估值分离。先读 [模块设计](../modules/math.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/mahjong/scoring/ 及 tests/TASK-019/、reports/TASK-019/、本卡和 progress/handoffs/TASK-019.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
覆盖庄闲、自摸荣和、供托本场、赤宝与无役。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
