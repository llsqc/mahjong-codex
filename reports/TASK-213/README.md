# TASK-213 偏好页候选

REVIEW，视觉待验。基线 10b4978，dev/task-213。仅为 Desktop 组件，本卡无独立可运行入口。提交用 `git log -1 --oneline -- reports/TASK-213` 定位。

## 设计依据与差异

已用 view_image 打开 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/control/scratch/visual-v31/ 中的 html-home.png 和 html-settings.png。核对 3980c50 的 prototypes/desktop/index.html 中 prefs、fields 和样式。本树缺 docs/17-desktop-ui.md，按 7bf0d53 版本核对。
1440×900 参考图中，顶栏下方为 1140 宽版心，左侧白卡起点 (150,141)，宽 680，圆角 16，内边距水平 21、垂直 19。三个 150×41 下拉框右对齐，纵向间距 16，按钮高 42。页面标题与返回按钮由本组件提供，导航由外壳提供。实现按这些尺寸布局，实际坐标待测。

相对 HTML 增加同一操作行的“不透明度与快捷键”入口，默认收起。展开后在卡内调整 50%–100%、三项按键及布局预览。说明改为真实来源已锁定，不承诺模拟超时。普通巡可选紧凑或详细。立直、同巡合法分歧、有效鸣牌应答按 V3.1 固定自动展开，沿用 DisplaySnapshot.AutomaticMode 和浮窗策略，无独立禁用开关。未改公共契约、旧设置存储格式、全局快捷键注册或旧测试。

## 接线与边界

- 217 将 PreferencesView(commands) 放入 ViewSlots.Preferences，持续 Present 含 Demo 的快照。仅演示且提供 SavePreferences 时页面允许应用。演示不要求真实来源和赛制，既有配置值保留。页面无来源选择或确认入口。
- SavePreferences 参数为 DisplayPreferences，应接 216 的 DemoController.SetPreferences 并回发 Preferences。演示设置在内存生效，不接真实 DesktopSession.Save。秒选项转 1000–5000 毫秒，旧非整秒值单独精确显示。v1/v2 存储仍按原规则验证。
- 成功后及“返回对局”走 DemoCommand("home")，由 217 切回 ShowAssistant()。取消修改或 Esc 回滚草稿，失败保留草稿和错误提示。快捷键仅保存配置，启用由宿主负责。

## 离线复验

从本树 dotnet 目录执行 PowerShell，使用已有 scratch 目录。

```powershell
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ../scratch) packages
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task213
```

锁定还原成功。首次编译发现 StackPanel 字体属性错误，已改附加属性。最终 Release 构建成功，9 通过、0 失败、0 跳过。覆盖合成演示无源保存、离开演示、恢复默认、非法按键和透明度四例、宿主失败、合成 v1/v2 往返。VSTest 提示使用用户临时目录。输出 dotnet/src/Desktop/bin/Release/net10.0-windows/MahjongCodex.Desktop.dll。

未启窗、无候选截图。217 需在最终候选目录验证 1440×900、1120×760、窄屏和 125% 缩放，检查版心、卡片位置、下拉选中值、焦点和裁剪、展开预览、应用回首页与再进入、热键冲突及浮窗自动展开。截图仅存本地 scratch。未跑其他测试，未使用游戏、真实日志、网络、账号、额度或推理，未发布。
