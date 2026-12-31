# TASK-212 独立浮窗候选 · 视觉待验

分支 dev/task-212，基线 10b4978。使用 7bf0d53 的 AGENTS.md、工作流末节及桌面定稿，核对 3980c50 的 prototypes/desktop/index.html。通过 view_image 已读取控制树 scratch/visual-v31 下的 html-home、compact、detail、call、other、small、narrow、scaled PNG。未启动任何窗口，无候选截图或视觉通过结论。

## TASK-217 接线

在 WPF UI 线程使用与 DemoController 相同的 IClock。主窗先设为 Application.MainWindow。每个宿主使用独立 presenter 和 Window，首次发布之前 Attach。演示入口可以这样初始化。

```csharp
var floating = new OverlayWindow(clock);
var presenter = new OverlayPresenter(commands, clock);
presenter.Attach(floating);
presenter.Hide();

void ToggleOverlay()
{
    presenter.ToggleVisibility();
    if (!presenter.Hidden) presenter.Present(controller.Current);
}
```

- 217 将传给主页、浮窗的 commands.DemoCommand 参数 overlay 路由至 ToggleOverlay。其余参数交给控制器。抓手栏 × 也调用此命令。controller.Changed 在 UI 线程重新 Present(controller.Current)，回到主页外、停止或 Esc 调 Hide()。显示后必须重发当前合成快照。V 调 ToggleLayout()，H 调 ToggleOverlay()，主窗退出调 floating.Close()。不需要为浮窗构造 ComparisonView，旧 ComparisonContent 仅保留兼容通知。
- 演示按 DisplaySnapshot.Demo 识别。输入仍须满足共享 Ready 与 At(now) 校验，沿用同一单调时钟及合法建议。模拟标识始终在抓手栏，隐藏实时倒计时，不用自由文本冒充动作。other 清掉建议，call 只接收有效应答，self 按正常决策展示。合成回看按场、局、巡、模式或会话变化清旧。真实链路继续防旧代号及迟到结果，默认穿透且不激活。过期令 Expired 为真并隐藏实窗，保留兼容的无建议 Status，窗口计时器负责 Tick。
- 默认按显示器工作区自动定位，先右后左避开主窗，两侧都放不下时采用原型右 2%、下 5% 留白，可能遮住主窗右下内容。演示可拖动抓手，拖后保留独立位置。若明确指定位置，调用 floating.Place(x, y, dpi)，参数为物理屏幕锚点和目标 DPI，初始偏移为右下各 16 DIP，按工作区限位。无需挂接主窗内容区。

## 复验对照

| HTML 1440×900 | 候选设计与待查 |
|---|---|
| compact 315×188 | 墨绿、抓手、切换与关闭、35×50 牌槽、首选、来源、向听与未见上限、三席横排 |
| detail 400×428 | 立直或同巡有效分歧展开，48×68 牌槽，风险、待牌、理由、顺位与打点。按输入顺序取首选外前两行，风险优先第一位立直者，无立直时取上家 |
| call 400×148 | 仅在合法动作能唯一确认时显示来牌和相对座位，显示建议与理由，锁定详细模式 |
| other 187×42 | 收缩胶囊，保留模拟标识与可用警告，清除旧牌与候选 |

高度随证据换行。与 HTML 的已知差异包括保留未见上限 ≤、有证据时增加牌河依据、警告过长时加宽状态条、工作区不足时整体等比缩小，未复刻浏览器外阴影。待 217 合入 210 牌面和 216 快照后，对 1440×900、1120×760、窄屏与 125% 的目标窗口单独截图，复核字体、留白、裁剪、拖动及焦点、点击穿透、主窗遮挡、反复显隐、过期撤销和跨场切换。只用合成数据，原型与候选图留在各自本地 scratch。

## 无窗口验证

在本树 dotnet 下执行 PowerShell。

```powershell
$env:NUGET_PACKAGES = Join-Path (Get-Location).Path '../scratch/packages'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task212
```

离线还原成功，Release 构建成功，10 通过、0 失败、0 跳过。覆盖模拟标识、手动布局、合法分歧、立直、试打隔离、回看、收缩、鸣牌过、失焦过期、来源隔离、XAML 属性及正负坐标。首次编译同程序集 TileFace 解析失败后采用主页已有的后台绑定方式。测试器提示 VSTEST_ARTIFACTS_DIRECTORY 未设置，回退到用户临时目录。组件输出 dotnet/src/Desktop/bin/Release/net10.0-windows/MahjongCodex.Desktop.dll，独立运行入口由 217 组装。未运行其他套件、未读真实日志、未接实机、网络、账号、额度或推理，未发布。
