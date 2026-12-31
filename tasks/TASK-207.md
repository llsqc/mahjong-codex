# TASK-207 桌面演示牌谱加载

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-206
工作树 cs-library

## 技术选型与归属
第二十批，C# 迁移子总控 integration/csharp。Windows x64、.NET 10 WPF/MVVM，C#、XAML、xUnit，209 用 PowerShell 本地打包。复用 200–206，不涉及 122–125 或发布。不可新增外部依赖。
## 目标
实现 MahjongCodex.App.Demo.DemoLibrary 静态 Task<ImmutableArray<DemoMatch>> LoadAsync(string directory, CancellationToken token)。严格只读固定20份 demo-01..20.json，校验 SHA256 白名单（随源码固定，基于本树 scratch/demo-v1 逐字节计算）、schema、顺序与场次。复用 ReplayIndex 和 Simulation，组装每场每局每巡本人手牌与结算；保留所有注释为离线旁路，决策文本仅匹配 seq，不从注释构造真实动作。验证 20/140/13826/1498、四家点数、负例。
共同契约 dotnet/src/App/Demo/DemoModels.cs 只读。DemoHand.Notes 为本局全部注释，DemoTurn.Notes 只取同 seq。固定 git show 26789b7f0f353c77d1550d9a15f71aaf4fed19e3:docs/18-demo-records.md、同版 tests/TASK-121/Program.cs。仅使用子总控提供的本树 scratch/demo-v1（不可提交）和合成样本。禁止向实时系统、悬浮窗或推理链传递演示数据，注明合成演示。设计固定提交 3980c50:docs/17-desktop-ui.md。
## 写入范围
dotnet/src/App/DemoLibrary/、dotnet/tests/App.Tests/Demo/Task207/、tests/TASK-207/、reports/TASK-207/、本卡和 progress/handoffs/TASK-207.md。工作树 cs-library，其他卡与公共工程只读。
## 验收
从 dotnet 离线还原，dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task207。仅限定无窗口测试，禁开窗、截图、游戏、真实数据、联网、推理、额度、全局测试、推送、发布、提交产物。记录覆盖、重现与未验项。

## 进度
固定库加载与逐巡投影完成。限定 Release 测试 8/8 通过，详见[报告](../reports/TASK-207/README.md)与[交接](../progress/handoffs/TASK-207.md)。
