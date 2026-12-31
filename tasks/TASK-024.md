# TASK-024 理由核验

状态 DONE
优先级 P0
模块 decision
依赖 TASK-023
工作树 verifier

## 目标
校验事实引用，矛盾时改用可验证短句。先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/decision/verify/ 及 tests/TASK-024/、reports/TASK-024/、本卡和 progress/handoffs/TASK-024.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
注入假现物、错误进张差、错误点差，不展示错误数字。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第七批离线开发。实现可注入 Scheduler 的 verify(Request, Answer) 回调，保留轮次和合法动作，阻止错误引用和未经证实的数字，无法安全修复时拒绝。

已完成回调和真实调度离线验证，11 项通过。见[报告](../reports/TASK-024/README.md)和[交接](../progress/handoffs/TASK-024.md)。

总控离线验收通过。11 项通过，理由限于同动作的本地精确事实。
