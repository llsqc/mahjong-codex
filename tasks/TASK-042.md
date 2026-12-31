# TASK-042 离线决策整合

状态 REVIEW
优先级 P0
模块 decision
依赖 TASK-023 TASK-027 TASK-031 TASK-032 TASK-033 TASK-034
工作树 offline

## 目标
用独立编排层连接 023 与 031–034、027。提供可注入的参考、推理和核验接口，P1 结果独立输出，不改 v1 契约，不等待 024。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/decision/offline/ 及 tests/TASK-042/、reports/TASK-042/、本卡和 progress/handoffs/TASK-042.md。公共接口调整交由总控。

## 验收
用合成输入验证单次请求、缓存命中与失效、缺失数据降级、取消和跨局清理。核对诊断编号与事实边界，交接 024 接线方式。 仅离线非视觉验证，模拟不替代实机验收。

## 进度
第七批离线开发，独立工作树 .worktrees/offline。
已接入 023、031–034 与 027。16 项合成离线验证通过，024 注入方式见交接。未验证真实服务或实机。
