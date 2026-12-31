# TASK-060 终局策略接入决策调度器

状态 DONE
优先级 P0
模块 decision
依赖 TASK-023 TASK-042 TASK-045 TASK-055 TASK-056
工作树 strategy

## 目标
复用 055 的 Comparison.v1_facts()，在有充分上下文时将同轮终局事实交给调度器，保留本地策略解释。保持原接口兼容，不改变最终动作权限、v1、合法动作集和单次请求规则。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/decision/__init__.py、src/decision/offline/__init__.py、src/decision/endgame/ 及 tests/TASK-060/、reports/TASK-060/、本卡和 progress/handoffs/TASK-060.md。其他路径修改请求交总控。

## 验收
模拟客户端捕获请求，验证东四、南四、小幅领先、直击和非直击、同分、缺上下文降级、缓存与取消。分开事实和估计，不放宽核验；回归 023、042、045、055、056。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十一批独立工作树 .worktrees/strategy，基于第十批主线，不依赖同批分支。

已完成同轮终局事实合入、策略本地保留及 6 项离线测试，指定回归 63 项通过。见 reports/TASK-060/README.md 与 progress/handoffs/TASK-060.md。仅模拟，待总控验收。

总控离线验收通过。6 项通过，显式目标与充分上下文下附带终局事实。
