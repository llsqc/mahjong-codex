# TASK-206 交接

- REVIEW，dev/task-206，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-ui，基线 1ba69a45de8d140e6d0b3146f20d7a102981b775。
- App.xaml.cs 和 OfflineHost.cs 接 200–205。App/UI 下 DesktopSession 负责校时、端口、偏好与撤销，TurnEvidence 接 088 和 091 类型，ReplayIndex 接 090 至 205。仅新增 App.Tests/V31/Task206、报告及本卡文档。无共享工程、锁或接口变更请求，无待提交生产文件。
- [报告及完整命令](../../reports/TASK-206/README.md)。Windows x64 SDK 10.0.405，本树 dotnet 目录锁定离线还原，Release 仅 FullyQualifiedName~Task206 最终 20/20 通过。根目录 python scripts/manage.py check、git diff --check、git diff --cached --check。
- 无卡内阻塞。未验窗口、截图、实际快捷键、DPI、真实来源、网络、账号额度、推理、20 场、全局测试和发布。未接逐候选打点与顺位、独立参考理由与原始核验时刻、未开放的特殊应答、历史推荐。回放只接合成事件，注释旁路，真实入口关闭。
- 停写后请 integration/csharp 在上述目录先 git status -sb，按报告复验并审阅。验收合入后再派 097，098 关注配置隔离与 v1 回退。未改看板，未推送。

## C# 路线验收 DONE
审核 35259b3d，开发树与集成树分别复验。App Release 20/20，仅限任务卡范围。 仅离线，无实机或云端验证。
