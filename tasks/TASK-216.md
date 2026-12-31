# TASK-216 正式主页演示控制器

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-209
工作树 cs-sim

## 归属与选型
第二十一批，integration/csharp，迁移子总控验收。C# WPF MVVM .NET 10 Windows x64，接续 200–209，仅做 UI 还原与合成演示融合，暂停新增功能、发布和 097。固定 git show 3980c50:prototypes/desktop/index.html 和 docs/17-desktop-ui.md。必须通过 view_image 读取 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/control/scratch/visual-v31/html-home.png 和对应 html-history/settings/compact/detail/call/other/small/narrow/scaled.png 实际参考图。1440×900 时白色顶栏64、版心1140、牌桌234、双卡492/632。不可复制示例牌例填补未知值。

## 目标
使用 207 DemoLibrary 与 208 DemoPlayer 设计独立控制器和紧凑横排控件。交付 MahjongCodex.App.IntegratedDemo.DemoController(ImmutableArray<DemoMatch> matches, IClock clock) : IDisposable，公开 DisplaySnapshot Current、DisplayCommands Commands、event EventHandler? Changed、void Tick()、void SetPreferences(DisplayPreferences value)。另有 PlaybackBar(DemoController controller) 控件，提供切20场、局、上一巡下一巡、播放暂停与进度条。只更新合成快照，不经真实宿主推理。当前场 History 与所选巡双向联动。用 087/083/088 在离线复盘内取证，只有同巡合法唯一匹配的模拟注释才用于合成显示，缺失未知。无真实调用或写盘。注明供217接线的命令。
公共约定见 Desktop/Presentation/DisplayPorts.cs 和 DisplaySnapshot.cs。演示数据从 DemoController 经 DisplaySnapshot.Demo 提供，Playback 插槽只在主页和复盘显示。合成展示绝不作为真实源、真实建议或真实耗时；场、局和巡切换清旧。ViewSlots.Comparison 由215负责整块双栏，211 不重复。主题保留原键，牌面按调用处比例缩放。保持原 API 兼容，禁止读未合并分支。

## 写入范围
dotnet/src/App/ 下 IntegratedDemo/，dotnet/tests/App.Tests/Restore/Task216/、本卡、reports/TASK-216/、progress/handoffs/TASK-216.md。建议工作树 cs-sim。不得修改公共工程、锁文件或其他路线。

## 验收
dotnet 下还原锁定本项目，dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task216，测试类名含卡号。仅合成、无窗口逻辑和构建，未实测不得声称通过。仅迁移子总控在 217 负责启动本程序离线演示、仅截目标窗口与对照，禁止全屏、其他应用、游戏、真实日志、联网、账号、推理、全局测试、发布和推送。报告接口、截图对照要点及实际未验。

## 开发进度
已提交候选复核。控制器、共用播放条及离线取证完成，Task216 限定测试 3/3 通过。视觉待验，由 217 接线并实窗复核。见 [报告](../reports/TASK-216/README.md) 和 [交接](../progress/handoffs/TASK-216.md)。
