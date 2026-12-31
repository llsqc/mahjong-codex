# TASK-077 网页协同与统一决策入口集成

状态 DONE
优先级 P0
模块 akagi
依赖 TASK-023 TASK-056 TASK-060 TASK-062 TASK-067 TASK-072
工作树 webflow

## 目标
实现可注入的网页协调器，按公共接口连接四个替身与真实 072 Session，等待参考时仍可处理新事件，提供离线演示。 先读 [公共接口](../docs/12-web-contract.md) 与 [版本调研](../docs/11-akagi-web.md)。

## 写入范围
src/web/flow/、tests/TASK-077/、reports/TASK-077/、本卡和 progress/handoffs/TASK-077.md。其他变更交总控。

## 验收
两赛制模拟适配器与模拟 Codex。覆盖正常、迟到、无参考、失同步、取消、重复、跨巡、关闭、复盘。无参考不请求，缺状态不展示。 仅限本卡测试，记录复现命令、环境与限制。禁止真实 Codex、账号与额度查询。

## 进度
第十五批独立工作树 .worktrees/webflow，只用合成数据和模拟客户端，不读真实日志，不调用其他同批分支。

已完成 Flow、双赛制离线演示与 12 项测试。真实 072 Session 对接四路替身，等待总控复验。见[报告](../reports/TASK-077/README.md)与[交接](../progress/handoffs/TASK-077.md)。

总控离线验收通过。注入式协调器双赛制模拟 12 项通过。 真实联调待 078。
