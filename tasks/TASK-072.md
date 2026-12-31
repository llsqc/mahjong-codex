# TASK-072 统一体验版与桌面决策入口

状态 DONE
优先级 P0
模块 decision
依赖 TASK-023 TASK-042 TASK-056 TASK-060 TASK-061 TASK-062 TASK-066 TASK-067 TASK-068
工作树 unified

## 目标
提取可供手动体验版和后续桌面主流程共用的决策入口。接收同步可见前缀、状态、合法窗口、规则、截止和注入客户端；共用 060 调度、056 核验及 062 复盘。迁移 067 合成入口，提供手动逐巡和模拟桌面事件两种适配调用，保持 067 兼容。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/decision/unified/、src/decision/pipeline/ 及 tests/TASK-072/、reports/TASK-072/、本卡和 progress/handoffs/TASK-072.md。其他变更交总控。临时产物限本树忽略目录。

## 验收
同一快照经两种适配路径比较动作、事实、编号、兜底及复盘。覆盖双赛制、取消与迟到、重复、缺参考、时限及资源回收。只用合成事件和模拟 Codex，不接窗口、不修改 src/manual/；提供总控可接入的代码示例及测试。 仅非视觉验证，记录复现命令、环境和限制。禁止把实发纳入自动测试。

## 进度
第十三批独立工作树 .worktrees/unified，基于第十二批已验收接口，不依赖同批分支。
已完成共用会话、双适配和 067 迁移。33 项编号测试通过，本机 CPU 合成双赛制两路结果一致，Codex 全模拟。见 [报告与示例](../reports/TASK-072/README.md) 和 [交接](../progress/handoffs/TASK-072.md)。

总控离线验收通过。手动与模拟桌面双赛制结果一致，CPU 参考与模拟 Codex 通过。
