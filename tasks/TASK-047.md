# TASK-047 可核验的战略理由

状态 DONE
优先级 P0
模块 decision
依赖 TASK-023 TASK-024 TASK-042
工作树 reasons

## 目标
丰富同一动作的中文解释，按本地可验证证据表达牌效与防守取舍。保持 verify 回调兼容；证据不足时沿用短句或拒绝，不改变选牌。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/decision/verify/ 及 tests/TASK-047/、reports/TASK-047/、本卡和 progress/handoffs/TASK-047.md。其他路径修改请求交总控。

## 验收
覆盖事实引用、跨家混淆、假现物、错误数字、无依据比较、字数上限及保守回退。联测离线调度，保留 024、042 回归。 只做离线非视觉验证，记录命令、环境、实际结果及限制。

## 进度
第八批独立工作树 .worktrees/reasons，以第七批已验收接口为准。

完成同动作牌效与分家防守理由核验及离线联测。047、024、042 共 37 项通过，待总控验收。见[报告](../reports/TASK-047/README.md)和[交接](../progress/handoffs/TASK-047.md)。

总控离线验收通过。9 项通过，组合牌效与分家防守证据，保留短句回退。
