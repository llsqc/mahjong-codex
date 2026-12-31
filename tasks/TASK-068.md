# TASK-068 Codex 决策输入压缩

状态 REVIEW
优先级 P1
模块 codex
依赖 TASK-007 TASK-022 TASK-032 TASK-056 TASK-060
工作树 compact

## 目标
基于 022 的实际请求格式实现可选的压缩序列化和离线还原检查。保留同轮编号、全部合法动作与身份、Akagi 参考、事实归属、精度、攻守和顺位信息，不修改 v1 或默认客户端。 先读 [模块设计](../modules/codex.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/codex_client/compact/ 及 tests/TASK-068/、reports/TASK-068/、本卡和 progress/handoffs/TASK-068.md。其余接口变更交总控。构建产物限本树忽略目录。

## 验收
以双赛制合成请求对照原始格式，报告序列化字节、耗时与节省比例。验证无损还原、同动作引用、不可压缩时回退、无隐藏信息泄露。禁止发送真实请求，不把字节节省推算为真实延迟或额度。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十二批独立工作树 .worktrees/compact，基于第十一批已验收接口，不依赖同批分支。
已完成可选列式序列化、择短回退与离线还原核验。6 项测试通过，双赛制 6 个合成样本见[报告](../reports/TASK-068/offline.md)和[交接](../progress/handoffs/TASK-068.md)。未接入默认客户端。
