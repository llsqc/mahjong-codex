# TASK-208 桌面 V3.1 播放器

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-206
工作树 cs-player

## 技术选型与归属
第二十批，C# 迁移子总控 integration/csharp。Windows x64、.NET 10 WPF/MVVM，C#、XAML、xUnit，209 用 PowerShell 本地打包。复用 200–206，不涉及 122–125 或发布。不可新增外部依赖。
## 目标
实现 MahjongCodex.App.Demo.DemoWindow(ImmutableArray<DemoMatch> matches) WPF 主演示窗口与无窗口播放器逻辑，使用 200 暖白墨绿主题和 TileFace 原组件，复用 V3.1 界面风格。20场选择、切局、上下一巡、播放暂停、进度拖动定位、牌面含赤五摸牌副露、牌河、点数、局结算及最终结算、本人实际动作和模拟建议注释，缺失未知。默认一眼看到手牌。保留明确模拟标签，窄屏滚动。测试边界、切换、计时器释放和选择一致性。提供进入原 V3.1 三页界面的按钮，public event EventHandler? OpenAssistantRequested 交209接线。
共同契约 dotnet/src/App/Demo/DemoModels.cs 只读。DemoHand.Notes 为本局全部注释，DemoTurn.Notes 只取同 seq。固定 git show 26789b7f0f353c77d1550d9a15f71aaf4fed19e3:docs/18-demo-records.md、同版 tests/TASK-121/Program.cs。仅使用子总控提供的本树 scratch/demo-v1（不可提交）和合成样本。禁止向实时系统、悬浮窗或推理链传递演示数据，注明合成演示。设计固定提交 3980c50:docs/17-desktop-ui.md。
## 写入范围
dotnet/src/App/DemoPlayer/、dotnet/tests/App.Tests/Demo/Task208/、tests/TASK-208/、reports/TASK-208/、本卡和 progress/handoffs/TASK-208.md。工作树 cs-player，其他卡与公共工程只读。
## 验收
从 dotnet 离线还原，dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task208。仅限定无窗口测试，禁开窗、截图、游戏、真实数据、联网、推理、额度、全局测试、推送、发布、提交产物。记录覆盖、重现与未验项。

## 进度
播放器、演示窗口与交接完成。Release 无窗口限定测试 8/8 通过，未开窗，207/209 联调待整合。见[报告](../reports/TASK-208/README.md)及[交接](../progress/handoffs/TASK-208.md)。
