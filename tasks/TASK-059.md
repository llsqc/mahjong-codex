# TASK-059 决策复盘与错误分析

状态 DONE
优先级 P1
模块 replay
依赖 TASK-007 TASK-008 TASK-023 TASK-027 TASK-042 TASK-044 TASK-049
工作树 reviewlog

## 目标
实现离线逐巡记录与脱敏导出。按决策编号关联 Akagi 参考、Codex 返回、最终展示和玩家实际操作，统计分歧、改选、理由修正、兜底及超时。缺失字段记未知，不从动作反推未观察的模型结果。 先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/replay/reviewlog/ 及 tests/TASK-059/、reports/TASK-059/、本卡和 progress/handoffs/TASK-059.md。其他路径修改请求交总控。

## 验收
合成回放覆盖重复、乱序、迟到、取消、换局、缺答和修正。明确分母及可比较集合，验证不泄露账号、原始请求、私密文本、未来事件或隐藏牌。仅显式写入本地，040 后续负责交互对照。 限离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第十批独立工作树 .worktrees/reviewlog，基于第九批已验收接口，不依赖同批分支。
完成逐巡记录、统计与显式脱敏导出，14 项合成测试通过。双赛制共 42 次机会，原答复缺失保持未知。见 [离线报告](../reports/TASK-059/README.md) 和 [交接](../progress/handoffs/TASK-059.md)。

总控离线验收通过。14 项通过，复盘仅记录可观察信息，按可比较样本统计。
