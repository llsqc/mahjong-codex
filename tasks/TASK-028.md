# TASK-028 桌面主流程联调

状态 TODO
优先级 P0
模块 control
依赖 TASK-009 TASK-014 TASK-015 TASK-024 TASK-025 TASK-026 TASK-027 TASK-042 TASK-043 TASK-044 TASK-045 TASK-046 TASK-047 TASK-048 TASK-049 TASK-052 TASK-055 TASK-056
工作树 -

## 目标
先组合 024 与 042，复用 043、044 的基准和场景回归。核对 045、047 组合后按 046、048、049 复跑副露、稳定性与故障场景。连接实时帧与回放、状态、决策、展示、日志和关闭清理。组合 055 终局事实和 056 特殊动作证据，验证请求与回退。先读 [模块设计](../modules/control.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/app/ start.ps1 及 tests/TASK-028/、reports/TASK-028/、本卡和 progress/handoffs/TASK-028.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
Steam 两赛制完整练习，断网、失焦、换局后无残留。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
