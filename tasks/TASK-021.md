# TASK-021 Akagi 适配器

状态 TODO
优先级 P0
模块 akagi
依赖 TASK-004 TASK-007 TASK-008 TASK-018
工作树 -

## 目标
用可见事件驱动本地引擎并校验首选。先读 [模块设计](../modules/akagi.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/akagi/ 及 tests/TASK-021/、reports/TASK-021/、本卡和 progress/handoffs/TASK-021.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
回放多局、重置、崩溃、错误编号、非法首选和两赛制差异。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
