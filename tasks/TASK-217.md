# TASK-217 正式主页入口与实窗验收

状态 ASSIGNED
优先级 P0
模块 ui
依赖 TASK-210 TASK-211 TASK-212 TASK-213 TASK-214 TASK-215 TASK-216
工作树 cs-render

## 归属与选型
第二十一批，integration/csharp，迁移子总控验收。C# WPF MVVM .NET 10 Windows x64，接续 200–209，仅做 UI 还原与合成演示融合，暂停新增功能、发布和 097。固定 git show 3980c50:prototypes/desktop/index.html 和 docs/17-desktop-ui.md。必须通过 view_image 读取 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/control/scratch/visual-v31/html-home.png 和对应 html-history/settings/compact/detail/call/other/small/narrow/scaled.png 实际参考图。1440×900 时白色顶栏64、版心1140、牌桌234、双卡492/632。不可复制示例牌例填补未知值。

## 目标
接线 210–216，默认进入正式三页主页，取消独立演示首屏，演示和真实链路隔离，独立浮窗，首屏默认有效，定向回归与实际目标窗口逐页截图对比整改。交付新目录 EXE、ZIP、截图及差异证据，未验不得 DONE。
公共约定见 Desktop/Presentation/DisplayPorts.cs 和 DisplaySnapshot.cs。演示数据从 DemoController 经 DisplaySnapshot.Demo 提供，Playback 插槽只在主页和复盘显示。合成展示绝不作为真实源、真实建议或真实耗时；场、局和巡切换清旧。ViewSlots.Comparison 由215负责整块双栏，211 不重复。主题保留原键，牌面按调用处比例缩放。保持原 API 兼容，禁止读未合并分支。

## 写入范围
dotnet/src/App/ 下 App.xaml.cs、UI/、IntegratedDemo/ 及整合必要的 Desktop 视图，dotnet/tests/App.Tests/Restore/Task217/、本卡、reports/TASK-217/、progress/handoffs/TASK-217.md。集成可写 migration/demo/ 构建脚本。建议工作树 cs-render。不得修改公共工程、锁文件或其他路线。

## 验收
dotnet 下还原锁定本项目，dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task217，测试类名含卡号。仅合成、无窗口逻辑和构建，未实测不得声称通过。仅迁移子总控在 217 负责启动本程序离线演示、仅截目标窗口与对照，禁止全屏、其他应用、游戏、真实日志、联网、账号、推理、全局测试、发布和推送。报告接口、截图对照要点及实际未验。
