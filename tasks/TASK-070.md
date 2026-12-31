# TASK-070 真实 Codex 与 Akagi 限次联测

状态 BLOCKED
优先级 P0
模块 codex
依赖 TASK-009 TASK-021 TASK-022 TASK-023 TASK-056 TASK-060 TASK-062 TASK-067
工作树 joint

## 目标
基于 022 DecisionClient 与已验收的 067 模式做独立联测入口，使用真实本机 Akagi 与现有登录的 Codex 订阅，合成双赛制本人可见牌局。保留 4.5 秒兜底和 5 秒上限，逐项报告本地、预检、推理、核验、最终交付和回退。不得依赖同批 072。 先读 [模块设计](../modules/codex.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
benchmarks/joint/ 及 tests/TASK-070/、reports/TASK-070/、本卡和 progress/handoffs/TASK-070.md。其他变更交总控。临时产物限本树忽略目录。

## 验收
先用模拟测试上限、异常、缺参考、超时和重启防重发。按 AGENTS.md 第十三批限次规则执行一次显式联测，入口默认离线。固定本树 scratch 下唯一账本，发送前原子占位并持久化，跨重启防重复。逐场记录脱敏状态与实际 turn/start 数，包括未发原因。缺可用额度或环境不支持时完成离线部分并如实标明，绝不据小样本推断达标率。 仅非视觉验证，记录复现命令、环境和限制。禁止把实发纳入自动测试。

## 进度
第十三批独立工作树 .worktrees/joint，基于第十二批已验收接口，不依赖同批分支。

2026-12-31 默认离线入口和固定账本完成，模拟 17 项通过。唯一一次显式联测在东风战额度预检时触发 4.5 秒兜底，半庄战停止云端流程。合计占位 0，turn/start 0。双赛制真实 Akagi 均在 5 秒内交付。真实推理验证阻塞，本批禁止重试，恢复需另获新批次授权。见[报告](../reports/TASK-070/README.md)与[交接](../progress/handoffs/TASK-070.md)。
