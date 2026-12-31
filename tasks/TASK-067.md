# TASK-067 完整离线决策链路整合

状态 DONE
优先级 P0
模块 decision
依赖 TASK-021 TASK-042 TASK-056 TASK-060 TASK-061 TASK-062 TASK-063
工作树 pipeline

## 目标
组合已验收本地算法、真实本机 021 Akagi、明确标注的模拟 Codex、核验和 ObservedOffline 复盘，提供可复跑的命令行入口。复用现有单次接口并支持注入，不依赖常驻分支。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/decision/pipeline/ 及 tests/TASK-067/、reports/TASK-067/、本卡和 progress/handoffs/TASK-067.md。其余接口变更交总控。构建产物限本树忽略目录。

## 验收
双赛制实际调用 CPU 验证同轮一致、一次请求、终局事实、理由修正、玩家改选与复盘。缺参考不得调用模拟推理，模拟超时降级与取消，单列真实和虚拟耗时。搜索仅非阻塞可选，不能改变决策期限。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十二批独立工作树 .worktrees/pipeline，基于第十一批已验收接口，不依赖同批分支。
双赛制离线入口及注入测试完成，真实单次 CPU 配合模拟 Codex，搜索关闭与开启各通过 8 个场景。详见 [报告](../reports/TASK-067/README.md) 与 [交接](../progress/handoffs/TASK-067.md)。

总控离线验收通过。4 项通过，双赛制离线整合，真实本机参考配合模拟 Codex。
