# TASK-074 网页 MJAI 事件与牌局状态同步

状态 REVIEW
优先级 P0
模块 akagi
依赖 TASK-007 TASK-008 TASK-015 TASK-018 TASK-072
工作树 webstate

## 目标
从四人开局按序推进 Replay，重建本人可见状态、动作窗口及合法集合。独立返回所有前缀和可决策快照。 先读 [公共接口](../docs/12-web-contract.md) 与 [版本调研](../docs/11-akagi-web.md)。

## 写入范围
src/web/state/、tests/TASK-074/、reports/TASK-074/、本卡和 progress/handoffs/TASK-074.md。其他变更交总控。

## 验收
东风及半庄普通摸舍全链，覆盖合法性、对手遮蔽、赤五、局界、鸣牌、立直、杠、断档和缺字段。不能可靠恢复的窗口明确停止，不编造按钮或振听。 仅限本卡测试，记录复现命令、环境与限制。禁止真实 Codex、账号与额度查询。

## 进度
第十五批独立工作树 .worktrees/webstate，只用合成数据和模拟客户端，不读真实日志，不调用其他同批分支。

已完成 Tracker、合成测试及交接。两赛制共 11 项离线测试通过，普通舍牌窗口经 018 与 072 核验。无可靠特殊动作证据时仅交付前缀。待总控验收，详见 [报告](../reports/TASK-074/README.md)。
