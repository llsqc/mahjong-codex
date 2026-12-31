# TASK-215 交接

- REVIEW，dev/task-215，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-cards，基线 10b4978。提交见 git log -1 dev/task-215 -- tasks/TASK-215.md。
- ComparisonModel.cs、ComparisonView.xaml 及代码后置实现主页双卡和候选、分歧、三家牌河依据。仅另改 Restore/Task215 测试、本卡、报告及交接。无公共契约变更，无计划外待交文件。
- 在上述目录先执行 python scripts/manage.py check。SDK 10.0.405，离线锁定还原和 Release 测试命令、组件 DLL 路径及参考图见 reports/TASK-215/README.md。仅 FullyQualifiedName~Task215，合成无窗口 7/7。
- 仅合入路线候选。视觉待验，未启窗或截图，无真实验证。211 保留完整 Comparison 插槽，216 提供已验证快照。217 在统一候选检查双栏、窄屏、缩放、试打与悬浮首选隔离、应答及切场清空。

## 组件功能入候选 DONE，视觉待 217 实窗验收
审核 4ffb23f，开发树与集成树分别复验。Desktop Release 7/7，仅限任务卡范围。 仅离线，无实机或云端验证。
