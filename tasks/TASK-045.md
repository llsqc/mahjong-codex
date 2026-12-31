# TASK-045 缓存与决策调度整合

状态 DONE
优先级 P0
模块 decision
依赖 TASK-023 TASK-031 TASK-042 TASK-043
工作树 reuse

## 目标
让调度器在离线控制器确认命中后复用同快照的进张与防守事实，计分仍按本轮事件生成。保持原调用兼容和 v1 契约，不改变截止时间。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/decision/__init__.py、src/decision/facts.py、src/decision/offline/ 及 tests/TASK-045/、reports/TASK-045/、本卡和 progress/handoffs/TASK-045.md。其他路径修改请求交总控。

## 验收
用调用计数证明命中时不重复全算。对照全算检查请求事实等价，覆盖未命中、旧版本、动作或快照不符、取消和换局。记录配对计时。 只做离线非视觉验证，记录命令、环境、实际结果及限制。

## 进度
第八批独立工作树 .worktrees/reuse，以第七批已验收接口为准。

已完成命中复用及逐轮计分。61 项离线测试通过，20 对请求等价。见[报告](../reports/TASK-045/README.md)与[交接](../progress/handoffs/TASK-045.md)。仅模拟验证，待总控验收。

总控离线验收通过。6 项通过，确认命中后复用进张和防守事实。
