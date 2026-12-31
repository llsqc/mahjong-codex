# TASK-211 正式对局助手主页

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-209
工作树 cs-home

## 归属与选型
第二十一批，integration/csharp，迁移子总控验收。C# WPF MVVM .NET 10 Windows x64，接续 200–209，仅做 UI 还原与合成演示融合，暂停新增功能、发布和 097。固定 git show 3980c50:prototypes/desktop/index.html 和 docs/17-desktop-ui.md。必须通过 view_image 读取 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/control/scratch/visual-v31/html-home.png 和对应 html-history/settings/compact/detail/call/other/small/narrow/scaled.png 实际参考图。1440×900 时白色顶栏64、版心1140、牌桌234、双卡492/632。不可复制示例牌例填补未知值。

## 目标
还原 HTML 顶部品牌与居中三页导航、页标题、分段回合按钮、播放与浮窗控制、墨绿波纹手牌桌、选牌高亮、局况及状态摘要、左右两栏留给 Comparison 插槽、决策过程、底部状态。首页默认展示手牌。ViewSlots.Playback 放精简场次局次巡控制条，勿重复控制条内容。调用 DisplayCommands.DemoCommand（self/other/call/play/overlay）。公开 MainPanelWindow.ShowAssistant() 切回首页。保持试打和原有签名。
公共约定见 Desktop/Presentation/DisplayPorts.cs 和 DisplaySnapshot.cs。演示数据从 DemoController 经 DisplaySnapshot.Demo 提供，Playback 插槽只在主页和复盘显示。合成展示绝不作为真实源、真实建议或真实耗时；场、局和巡切换清旧。ViewSlots.Comparison 由215负责整块双栏，211 不重复。主题保留原键，牌面按调用处比例缩放。保持原 API 兼容，禁止读未合并分支。

## 写入范围
dotnet/src/Desktop/ 下 MainPanel/，dotnet/tests/Desktop.Tests/Restore/Task211/、本卡、reports/TASK-211/、progress/handoffs/TASK-211.md。建议工作树 cs-home。不得修改公共工程、锁文件或其他路线。

## 验收
dotnet 下还原锁定本项目，dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task211，测试类名含卡号。仅合成、无窗口逻辑和构建，未实测不得声称通过。仅迁移子总控在 217 负责启动本程序离线演示、仅截目标窗口与对照，禁止全屏、其他应用、游戏、真实日志、联网、账号、推理、全局测试、发布和推送。报告接口、截图对照要点及实际未验。

## 进度
完成首页候选和无窗口测试，离线锁定还原、Release 本卡 8/8 通过。视觉待验，仅供路线候选合入。见 reports/TASK-211/README.md 和 progress/handoffs/TASK-211.md。由 217 组装并实窗对照。
