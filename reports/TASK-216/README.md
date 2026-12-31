# TASK-216 正式主页演示控制器

dev/task-216，基线 10b4978。无窗口功能通过，组件仅供候选集成，视觉待验。

## 217 接线

- 在 UI 线程用 207 的 DemoLibrary.LoadAsync 结果和单调 IClock 创建 MahjongCodex.App.IntegratedDemo.DemoController。用 new PlaybackBar(controller) 填 ViewSlots.Playback，主页和复盘共用，设置页隐藏。首帧直接分发 Current，此后 Changed 重新读取 Current。退出时停止外部计时、解除订阅并 Dispose。无需启动旧演示窗。
- DispatcherTimer 每 2 秒调用一次 Tick() 即可。208 DemoPlayer 只在播放时推进，局末自动停，再播放从本局首巡开始。SelectMatch、SelectHand、Seek 用零基索引。条内上下巡限本局。DemoCommand.Execute("next") 在局末进入下一局，末局回首局。
- Commands.DemoCommand 参数 self、other、call 暂停并切模式，play 切换播放。overlay 触发 OverlayRequested，由 217 控制独立浮窗；home 触发 HomeRequested，接 ShowAssistant()。SelectHistory.Execute(HistoryKey) 跳到当前场指定局巡，拒绝外场键，选择时仅广播最终位置。SelectTrial 接 TrialSelection，ResetTrial 清试打。SavePreferences 接 DisplayPreferences，亦可直接 SetPreferences，仅更新内存。
- 演示分支以 Demo 非空识别，直接使用 Current。Session 为空，Live 和 Ready 为假，不能走实时 At、AutomaticMode 或宿主。Turn.Key 内来源和代次沿用离线复盘的键空间，仅供动作比对。两路 Suggestion.Source 都是 Offline，分歧须在 Demo 分支检查同键两路并用 DisplayTurn.SameMove 比较。禁止转为 Cloud、Akagi 或真实耗时。Deadline 为离线展示占位，切换即清旧。
- 207 仅索引本人摸牌和副露后决策。other、call 保留选中位置，清 Turn、试打与模拟建议，不推测对手或鸣牌。需要鸣牌详细示例时由 217 单列独立合成场景。结算和终分仅供复盘，ActualText 仅由 ReplayIndex 已核实的 Played 生成。

## 取证与复现

087 Rules.Inspect 复核同一无特殊按钮窗口，按同序号唯一 decision 注释逐路严格匹配手切、摸切、赤牌与牌名。Codex 匹配才生成首选，任一路缺失均不展示联合解释。083 TileMath.ForDiscards 给出向听与未见进张上限，088 Defense.Facts 按动作和座位给出依据和估计。207 未保留完整事件前缀，风险仅取当巡可见状态，不外推立直后通过牌。未提供己方打点、顺位目标或推理时间。

Windows x64 SDK 10.0.405，树内 scratch/demo-v1 仅放 207 哈希固定的 20 份合成 JSON。在 dotnet 下执行

```powershell
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..) 'scratch/packages'
dotnet restore tests/App.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task216
```

Release 构建及 3/3 通过，失败 0，跳过 0。20 场、140 局、1498 个窗口，双路动作逐巡合法，三席风险与进张合计、历史定位、实际动作保留通过。覆盖重复、错序、非法、缺失、非决策批注，模式切换、过期试打、暂停、重播、局末停止、回调、释放。测试运行器提示 VSTEST_ARTIFACTS_DIRECTORY 缺失，回退用户临时目录。未测试真实链路，未执行全局测试、发布或推送。

## 视觉待验

已读指定 7bf0d53 流程与该提交的 docs/17-desktop-ui.md（当前树缺该文档）、3980c50 原型及 control/scratch/visual-v31/html-{home,history,settings,compact,detail,call,other,small,narrow,scaled}.png。原型未单列场局进度，按卡补充单行 32 DIP 白底圆角选择器、墨绿播放键及进度。未启窗、未截图，当前构建 dotnet/src/App/bin/Release/net10.0-windows/MahjongCodex.App.exe 尚未接入本组件。217 用最终候选同条件复核 1440×900、1120×760、窄屏、125% 下导航与牌桌偏移、下拉可读性、焦点、拖动和两页同步，留存对照及整改。
