# TASK-203 · 三家危险度、候选与 AI 分歧 · REVIEW

开发树 cs-evidence，dev/task-203，基线 21548f64f7df0f3582ab2ebb0908e4d1ae38424e。按 git show 3980c50b37aab23753a620f7fcb9529603041725 逐一读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md 和 reports/TASK-111/README.md。以 17 为准，HTML 仅静态参考。

## 入口和交接

- 在 UI 线程构造 MahjongCodex.Desktop.Comparison.ComparisonView(DisplayCommands commands)，实现 IDisplaySink。201 使用 ViewSlots.Comparison，202 如需复用须另建实例，容器负责滚动、显隐和悬浮窗布局。没有兄弟卡依赖。
- 206 按 [200 契约](../TASK-200/README.md) 先过滤端口、会话与旧序号，在提交、更新及到期时调用 Present(snapshot.At(clock.Now))。停止、断连、切源、失焦等立即广播 Revoke() 结果。视图整份替换，空巡折叠。FromPublished 以已发布结果的最晚有效核验时刻再次检查结构，不能独立判断宿主当前时间、旧端口或已撤销编号。禁止直接投递原始回调。宿主提供已核验合法动作、事实与原因，视图不计算牌效、风险、合法性枚举或胜率。
- 试打仅向 SelectTrial 传 TrialSelection(Key, Action)，ResetTrial 无参数。宿主重新核验当前键和合法动作后仅更新 Trial 并重投，首选保持原值。缺命令禁用按钮，全部合法动作仍可分别展开。普通巡紧凑，合法应答、分歧或任一对手立直展开。比较区稳定刷新保留手动收起，新触发或新键重算。
- 按 Legal.Actions 顺序，按 ID 和完整动作匹配证据。缺失或重复候选证据保留动作并标未知。上对下按 Self 加 3、2、1 取模，立直以 Position 为先，未知时用席位证据。文字估计单列标签。只有同键合法及时的两方齐全才展示对比和可用 ChoiceReason，理由缺失标未知。单独有效的 Primary 可独立显示。

## 复验

Windows x64、.NET SDK 10.0.405、net10.0-windows、xUnit 2.9.3。自本树根目录执行。

~~~powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task203
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
~~~

离线锁定还原 4 工程。首次 XAML 直接引用同程序集 TileFace 遇 MC3074，限定测试加 -v:n 复现。改为本控件后台创建共享 TileFace，未改工程或主题。Release WPF 编译通过，首轮 11 项通过，补测后 **15 通过、0 失败、0 跳过**。VSTest 提示临时产物目录回退到用户私有临时目录。

| 合成验证 | 预期与实际一致 |
| --- | --- |
| 三席及明细 | 081 State、Action，082 ParityAssert 精确比较三席次序、牌河、立直、估计和依据。三席独立触发，自己立直不触发。核对向听、进张种类与未见上限、打点及目标 |
| 同巡与应答 | 赤五、摸切、立直、目标与消耗牌差异触发，消耗顺序变化不触发。对手回合合法碰与过优先展开 |
| 时序及异常 | 082 ManualClock 核验界限与展示截止分开，到点清空。未来、迟到、跨代跨巡、缺方、错来源、非法动作无对比 |
| 撤销和选择 | 失焦、失同步、断连、停用、切源、未确认、窗口关闭、普通对手回合、枚举不全时无模型。试打恢复、错键、重复刷新和新增触发符合预期 |
| 缺数据 | 不伪造理由、首选或证据，区分零进张与未知，重复事实不任取 |

仅测试内存模型并编译 XAML。未启窗，未验证运行时绑定、资源加载、按钮交互、视觉效果、DPI、穿透、焦点、热键或实际撤销延迟。未联调 201/202/206，未运行原型、截图、读取真实日志、实机、网络、账号额度、推理、全局测试、发布或推送。
