# TASK-094 设置与桌面外壳 · REVIEW

开发树 cs-shell，dev/task-094，起点 677a114。Windows x64，SDK 10.0.405，net10.0-windows，WPF、System.Text.Json、xUnit 2.9.3、Test SDK 17.14.1。只读对照 src/settings、src/overlay 和 080 合成基线 a505fbfccfe48917462103a1d20c98828f910412。使用 081 Domain 和 082 Parity，无工程、锁文件和公共接口变更。

## 复验

从本树根目录开始。包源只读，包、临时合成配置均在本树 scratch 下。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原 4 个项目成功。最终连续两次 Release 29/29，0 失败、0 跳过，无编译警告。VSTest 提示 VSTEST_ARTIFACTS_DIRECTORY 未设置，使用用户临时目录。窗口仅编译，测试未实例化窗口、未创建真实调度器。

| 范围 | 预期与实际 |
|---|---|
| SettingsTests 16 项 | 缺文件不创建，v1 默认 null 路径、deep、5000 ms、balanced。未知风格回退。来源与赛制必须显式选择，两路就绪状态独立。中文路径及预留偏好往返，运行时强制深度均衡。损坏、重复、额外字段、类型、范围及共享路径拒绝。超长拒绝，文件占用时替换失败保留原件且无临时残留。均符合预期 |
| ShellTests 13 项 | 纯视图模型、手动队列和 ManualClock。两路各自正确标注牌局、同步和最终来源。旧端口、错误参考、错误动作、重复展示、过期、失同步、历史、非完整候选均无法显示。失焦、暂停、隐藏、换局、换源清空。4999 ms 可显示，5000 ms 清除并拒收排队结果。退出取消一次、清屏、解绑、注销回调，迟到调用无效 |
| 对照证据 | Fixtures.Load 取 domain.legacy 及 sources.pon_east_only、sources.pon_hanchan 共 3 条。前者复用合成请求与中文理由，后两条分别从两来源导出窗口构造快照，4 次赤五万手切展示，ParityAssert 对照首动作一致。另用 ParityAssert 比对 v1 默认设置。所比字段差异 0。未运行 Python 业务代码、事件还原、规则枚举或建议计算，合成 complete 标记仅用于展示测试 |

## 096 接线

- MahjongCodex.Desktop 下 DesktopSettings.Load/Save 接受显式本地配置文件。用新的 SettingsViewModel 和 SettingsWindow.ShowDialog() 收集 Selection，SetReady 分开更新状态。每次由宿主确认具体目标，Preferences.Effective() 取实际参数。不得在读取失败后自动覆盖原件。来源和赛制只在内存中选择。
- OverlayWindow(IClock).Model 使用共享单调时钟。宿主在 UI 线程 Bind(TableSession)，相同来源代号递增。SetPresentation(focused, paused, hidden) 传完整状态，焦点取目标窗口。Place 接收屏幕物理原点与 DPI，默认开启穿透，SetThrough(false) 允许拖动。由宿主提供窗口变化事件。
- 每个新快照（含失同步和无决策）按递增 Sequence 调 Begin(snapshot, token)，绝对截止点由上游按首次机会及配置取最早值。仅向该次返回的 IAdviceView 投递已校验的 Advice。后台 Show/Clear 通过 Dispatcher 排队，按端口实例隔离版本。同会话已展示编号去重。Cloud 和 Akagi 需附有效 BoundReference，Akagi 还需匹配首选。理由的事实核查归上游。
- 切换先 Unbind，再由宿主取消并释放旧源、清缓存，成功后重新 Bind。退出调用 Close，停止计时、解绑并释放模型，Lifetime 用于通知宿主取消。宿主另行等待外设异步释放。纯模型测试可直接 Dispose。

## 差异与限制

保留 v1 五字段，JSON 空白及转义可能不同。旧展示的可选向听、进张不在 Advice 内，不虚构数值。新增来源和同步标注，默认穿透。旧 Qt 坐标换算改用 Win32 物理坐标及 DPI 缩放偏移。计时器按 UI 线程调度，实际隐藏延迟未测。099 获授权后检查窗口绑定、置顶、无激活、穿透、拖动、混合 DPI 跟随、焦点事件和退出资源。未测实机、真实日志、捕获、网络、账号、额度、推理、全局测试或发布。
