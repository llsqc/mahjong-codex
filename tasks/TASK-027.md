# TASK-027 诊断与质量指标

状态 DONE
优先级 P0
模块 replay
依赖 TASK-007
工作树 metrics

## 目标
按决策编号记录阶段耗时、分歧、兜底和失败。先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/metrics/ 及 tests/TASK-027/、reports/TASK-027/、本卡和 progress/handoffs/TASK-027.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
离线样例核验分母、P95及隐私字段过滤。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第三批，独立工作树 .worktrees/metrics。按决策编号及端和赛制统计各阶段延迟、最近秩P95、漏检、云端与兜底、分歧、非法及过期结果。覆盖重复事件、失败分母、隐私白名单和无样本边界。

已实现 src.metrics.Metrics，复用 v1 领域校验和动作签名。8 项离线测试通过，管理及差异检查通过。真实双端与调度接入未测。见 [验证报告](../reports/TASK-027/README.md) 和 [交接](../progress/handoffs/TASK-027.md)。

总控验收通过。分组统计与隐私过滤，补回放、领域请求和指标的编号联测。
