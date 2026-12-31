# TASK-032 战略记忆与压缩

状态 DONE
优先级 P1
模块 state
依赖 TASK-007 TASK-008 TASK-015 TASK-016 TASK-019 TASK-020
工作树 memory

## 目标
按实际出牌更新战略与转守条件。先读 [模块设计](../modules/state.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/state/memory/ 及 tests/TASK-032/、reports/TASK-032/、本卡和 progress/handoffs/TASK-032.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
改选、换局、连庄及跨比赛清理。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第六批，独立工作树 .worktrees/memory。已实现单比赛逐行可见前缀记忆、实际动作重算、摘要变化和局界清理。13 项合成离线测试通过。打点和转守为有条件估计，尚未验证实战表现。见 [报告](../reports/TASK-032/README.md) 和 [交接](../progress/handoffs/TASK-032.md)。

总控离线验收通过。13 项通过，覆盖实际改选与跨局清理。
