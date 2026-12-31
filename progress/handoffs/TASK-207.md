# TASK-207 交接

- REVIEW，dev/task-207，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-library，基线 bc0e09e035ec09f7689d796cceb0eec6cf248d64。
- dotnet/src/App/DemoLibrary 下 DemoLibrary.cs 与 Manifest.cs 实现固定库入口。dotnet/tests/App.Tests/Demo/Task207 下 LibraryTests.cs 覆盖正反例。另改本卡、报告和交接。无公共接口请求，无待提交源文件。
- Windows x64 SDK 10.0.405，按[报告](../../reports/TASK-207/README.md)锁定离线还原及 Release Task207 无窗口 8/8。20 场、140 局、13826 事件、1498 窗口、1826 注释，逐巡手牌和逐局四家分数一致。根目录执行 python scripts/manage.py check、git diff --check、git diff --cached --check。
- 无卡内阻塞。仅固定合成自摸，未验其他结算、窗口、实机、真实日志、网络、账号额度、推理、全局测试和发布。
- 下一步由 integration/csharp 在上述树先 git status -sb，按报告复验并审阅。209 接线使用独立目录，仅放原样 20 份 JSON。208 显示合成演示标识，局注释全保留，逐巡只读同序号注释。不得用模拟文本填充 Played 或实时建议。

## C# 路线验收 DONE
审核 512d335c，开发树与集成树分别复验。App Release 8/8，仅限任务卡范围。 仅离线，无实机或云端验证。
