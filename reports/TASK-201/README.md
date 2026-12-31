# TASK-201 · V3.1 主面板与对局助手 · REVIEW

开发树 cs-panel，dev/task-201，基线 21548f64f7df0f3582ab2ebb0908e4d1ae38424e。以 git show 逐一读取 3980c50b37aab23753a620f7fcb9529603041725 的 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。17 优先，HTML 仅静态参考。按 TASK-200 报告冻结入口，未改共享类型、工程和依赖。

## 交付和接线

- MahjongCodex.Desktop.MainPanel.MainPanelWindow(ViewSlots slots, DisplayCommands commands) 实现 IDisplaySink。主窗 1120 × 760 DIP，内容宽不足 960 改顶部导航，扣除导航、页边及滚动预留后不足 680 改单列。三页由 TabControl 保持选择，Comparison、History、Preferences 各用独立 ContentControl，缺失折叠。无对应命令时按钮禁用。主题与牌面复用 200。首轮同程序集 XAML 引用 TileFace 报 MC3074，改在 Loaded 用 C# 创建原控件并绑定 Tile、Mark 后编译通过。
- 206 在 UI 线程分别给主窗和各插槽 sink 投递同一份 snapshot.At(clock.Now)。按 200 协议由宿主校验当前端口、代次、序号、建议和截止，定时到期广播 At，切源或停止等立即广播 Revoke 并同步状态。不要投递未核验或旧回调。主窗不另起时钟，关闭后忽略更新。无独立操作时钟，不将预算当倒计时。主窗显示已绑定来源、确认、同步与宿主状态。ConfirmTarget 参数为 TableSourceKind，目标实例与绑定由宿主确认，Stop 无参数。
- 手牌只将最后一个匹配摸牌移至右端，手切与摸切分别标色。首选理由、来源和同动作已知指标独立显示，三席立直按本人位置换算。试打选项使用完整合法动作原顺序，保留赤五、消耗牌、目标与手摸切。SelectTrial 传 TrialSelection，ResetTrial 无参数。宿主核对当前键和合法性后仅更新 Trial 并回投，复盘选择只更新历史，不能改 Primary。页面明示不操作游戏。
- 普通巡默认紧凑，按偏好、立直、同巡有效分歧或应答展开比较，试打展开查看对比。重复刷新保持手动收起，新信号或新键重算。无有效巡撤销动作和试打，对手回合可保留局面和警告。203 承担详细风险和双方对比，204 承担偏好，205 承担复盘，202 独立管理浮层。未引用兄弟类型。

## 复现

Windows x64，SDK 10.0.405，.NET 10 WPF，xUnit。自本树根目录执行。

~~~powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task201
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
~~~

锁定离线还原 4 工程。修复编译后首次 10 项通过，补测并清理 xUnit2031 后 12 通过、0 失败、0 跳过。VSTest 提示产物目录回退至用户私有临时目录。仅用 081 Domain 合成状态和动作、082 ManualClock 和本卡 XAML 静态结构，差异 0。

| 验收 | 项数 | 结果 |
| --- | ---: | --- |
| 宽窄往返、导航/插槽和确认绑定 | 2 | 断点与结构符合预期 |
| 手牌摸牌、试打、复盘和恢复 | 1 | 重复五万只分离一张，赤牌首选不变 |
| 三席立直、分歧、新信号和新键、应答 | 6 | 过滤错键与超时，保留合法顺序，收缩清旧提示 |
| 失焦、断连、停止、切源、失同步、撤销、截止 | 1 | 截止前一 tick 有效，到点清空 |
| 未知牌、缺字段和缺命令 | 2 | 不补值，不借其他候选事实 |

未执行窗口、图像、HTML、焦点、键盘、DPI、运行时资源与布局验证。未联调实际插槽、宿主时钟与命令，未接触实机、真实日志、账号、额度、网络、推理、全局测试、发布或推送。
