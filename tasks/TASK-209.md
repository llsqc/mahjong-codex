# TASK-209 桌面演示接线与本机交付

状态 ASSIGNED
优先级 P0
模块 ui
依赖 TASK-207 TASK-208
工作树 cs-delivery

## 技术选型与归属
第二十批，C# 迁移子总控 integration/csharp。Windows x64、.NET 10 WPF/MVVM，C#、XAML、xUnit，209 用 PowerShell 本地打包。复用 200–206，不涉及 122–125 或发布。不可新增外部依赖。
## 目标
默认从 EXE 同目录 demo-v1 载入离线牌谱，有目录时优先打开 DemoWindow，异常明确提示，缺席时保留原 V3.1。旧界面可从演示页按钮打开，不互相泄漏建议。提供离线 Windows x64 构建脚本、清单、无窗口整合测试，验证独立目录、20场摘要、首尾局交互及禁用真实入口。只在 scratch 产出交付文件。
共同契约 dotnet/src/App/Demo/DemoModels.cs 只读。DemoHand.Notes 为本局全部注释，DemoTurn.Notes 只取同 seq。固定 git show 26789b7f0f353c77d1550d9a15f71aaf4fed19e3:docs/18-demo-records.md、同版 tests/TASK-121/Program.cs。仅使用子总控提供的本树 scratch/demo-v1（不可提交）和合成样本。禁止向实时系统、悬浮窗或推理链传递演示数据，注明合成演示。设计固定提交 3980c50:docs/17-desktop-ui.md。
## 写入范围
dotnet/src/App/App.xaml.cs、dotnet/src/App/DemoDelivery/、migration/demo/、dotnet/tests/App.Tests/Demo/Task209/、tests/TASK-209/、reports/TASK-209/、本卡和 progress/handoffs/TASK-209.md。工作树 cs-delivery，其他卡与公共工程只读。
## 验收
从 dotnet 离线还原，dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task209。仅限定无窗口测试，禁开窗、截图、游戏、真实数据、联网、推理、额度、全局测试、推送、发布、提交产物。记录覆盖、重现与未验项。
