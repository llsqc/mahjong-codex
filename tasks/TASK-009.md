# TASK-009 双路径耗时对照

状态 TODO
优先级 P0
模块 replay
依赖 TASK-003 TASK-004 TASK-008
工作树 -

## 目标
同一批30个局面分别以截图和结构化输入提交相同 Akagi 参考。先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
scripts/bench/ 及 tests/TASK-009/、reports/TASK-009/、本卡和 progress/handoffs/TASK-009.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
两组各30次，记录冷暖、P50、P95、非法率、超时及额度可见性。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
