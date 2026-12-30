# TASK-024 理由核验

状态 TODO
优先级 P0
模块 decision
依赖 TASK-023
工作树 -

## 目标
校验事实引用，矛盾时改用可验证短句。先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/decision/verify/ 及 tests/TASK-024/、reports/TASK-024/、本卡和 progress/handoffs/TASK-024.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
注入假现物、错误进张差、错误点差，不展示错误数字。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
