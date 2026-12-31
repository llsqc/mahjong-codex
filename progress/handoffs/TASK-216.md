# TASK-216 交接

- REVIEW，dev/task-216，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-sim，基线 10b4978，交付提交取 git log -1 --oneline dev/task-216。
- 仅改 dotnet/src/App/IntegratedDemo/、dotnet/tests/App.Tests/Restore/Task216/、本卡、本报告与交接。无共享工程变更或接口请求。208 播放器与 207 合成库接到离线快照、复盘与共用播放条。
- [报告及接线命令](../../reports/TASK-216/README.md)列出环境、构建路径、截图参考与限制。锁定离线还原，Release Task216 无窗口 3/3，20 场 140 局 1498 窗口。执行 python scripts/manage.py check、git diff --check、git diff --cached --check。
- 视觉待验，仅合入候选。未启窗，未验证真实链路。当前场无鸣牌响应窗口，call 只清建议和标识模式。两路建议保持 Offline。217 负责外部 Tick、HomeRequested、OverlayRequested、逐页实窗与独立合成鸣牌验证。
- 迁移子总控在上述目录先 git status -sb，核对提交与干净状态，按报告复验。开发树停写，不推送。

## 组件功能入候选 DONE，视觉待 217 实窗验收
审核 7d2a90f，开发树与集成树分别复验。App Release 3/3，仅限任务卡范围。 仅离线，无实机或云端验证。
