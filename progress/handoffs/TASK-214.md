# TASK-214 交接

- REVIEW，dev/task-214，cs-review，基线 10b4978。提交号在本树运行 git log -1 --oneline 查看。仅供候选集成，视觉待验。
- dotnet/src/Desktop/History/ 三文件改为按局整行卡片、内联选中手牌与动作、播放结算及模拟批注。新增 dotnet/tests/Desktop.Tests/Restore/Task214/、本卡报告、交接，更新正式卡。无其他待提交项或公共工程请求。
- Windows x64 .NET 10，锁定本地缓存还原，dotnet 下 dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task214，4/4 合成无窗口测试通过。完整命令、参考图位置、组件 DLL 路径和复核清单见 reports/TASK-214/README.md。
- 未启动桌面程序，无候选截图。由 217 统一接入 210 主题、211 主窗及 216 控制器。确保 History 为单场，SelectedHistory 与 Demo 同步，DemoCommand 的 home 切回助手。需核查滚动定位、长文本、缩放与播放联动。
- 下次进入 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-review，先 git status -sb，再按报告复跑本卡。子总控核对差异后合入候选，实窗复核另记。

## 组件功能入候选 DONE，视觉待 217 实窗验收
审核 64c72f5，开发树与集成树分别复验。Desktop Release 4/4，仅限任务卡范围。 仅离线，无实机或云端验证。
