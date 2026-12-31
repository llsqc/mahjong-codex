# TASK-076 网页日志断线恢复与时效控制

状态 DONE
优先级 P0
模块 akagi
依赖 TASK-008 TASK-023 TASK-060
工作树 webguard

## 目标
管理失同步、代次、重放隔离、轮换、断线、重复和过期。注入单调时间，拒绝回放或恢复时补发。 先读 [公共接口](../docs/12-web-contract.md) 与 [版本调研](../docs/11-akagi-web.md)。

## 写入范围
src/web/guard/、tests/TASK-076/、reports/TASK-076/、本卡和 progress/handoffs/TASK-076.md。其他变更交总控。

## 验收
虚拟时钟覆盖半局接入、重连重放、截断、乱序、旧会话、截止相等、时间回拨和下一局恢复，证明无重复决策。 仅限本卡测试，记录复现命令、环境与限制。禁止真实 Codex、账号与额度查询。

## 进度
第十五批独立工作树 .worktrees/webguard，只用合成数据和模拟客户端，不读真实日志，不调用其他同批分支。
已实现 Guard，17 项离线测试通过，待总控验收。见 [报告](../reports/TASK-076/README.md) 和 [交接](../progress/handoffs/TASK-076.md)。

总控离线验收通过。断线与时效守卫 17 项通过。 真实联调待 078。
