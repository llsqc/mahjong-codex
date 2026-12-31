# TASK-212 独立悬浮窗还原

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-209
工作树 cs-float

## 归属与选型
第二十一批，integration/csharp，迁移子总控验收。C# WPF MVVM .NET 10 Windows x64，接续 200–209，仅做 UI 还原与合成演示融合，暂停新增功能、发布和 097。固定 git show 3980c50:prototypes/desktop/index.html 和 docs/17-desktop-ui.md。必须通过 view_image 读取 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/control/scratch/visual-v31/html-home.png 和对应 html-history/settings/compact/detail/call/other/small/narrow/scaled.png 实际参考图。1440×900 时白色顶栏64、版心1140、牌桌234、双卡492/632。不可复制示例牌例填补未知值。

## 目标
还原 HTML float 真实独立 WPF Window、抓手栏、首选牌、三席风险、分歧与候选、收缩条，支持紧凑和展开、过期关闭。禁止把完整主窗比较页塞入小窗。演示使用 DisplaySnapshot.Demo 标识，真实默认穿透不激活。说明如何通过 presenter 显示/隐藏、布局和独立定位，避免挡住主窗。
公共约定见 Desktop/Presentation/DisplayPorts.cs 和 DisplaySnapshot.cs。演示数据从 DemoController 经 DisplaySnapshot.Demo 提供，Playback 插槽只在主页和复盘显示。合成展示绝不作为真实源、真实建议或真实耗时；场、局和巡切换清旧。ViewSlots.Comparison 由215负责整块双栏，211 不重复。主题保留原键，牌面按调用处比例缩放。保持原 API 兼容，禁止读未合并分支。

## 写入范围
dotnet/src/Desktop/ 下 Overlay/、OverlayWindow.xaml 及 .cs、AdvicePanel.cs、ShellViewModel.cs，dotnet/tests/Desktop.Tests/Restore/Task212/、本卡、reports/TASK-212/、progress/handoffs/TASK-212.md。建议工作树 cs-float。不得修改公共工程、锁文件或其他路线。

## 验收
dotnet 下还原锁定本项目，dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task212，测试类名含卡号。仅合成、无窗口逻辑和构建，未实测不得声称通过。仅迁移子总控在 217 负责启动本程序离线演示、仅截目标窗口与对照，禁止全屏、其他应用、游戏、真实日志、联网、账号、推理、全局测试、发布和推送。报告接口、截图对照要点及实际未验。

## 进度
dev/task-212 在 cs-float 完成候选实现。离线锁定还原及 Release 定向测试通过 10/10，未启窗。视觉待验，仅供路线候选集成，TASK-217 负责实窗与截图复验。见[报告](../reports/TASK-212/README.md)及[交接](../progress/handoffs/TASK-212.md)。
