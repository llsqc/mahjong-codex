# TASK-202 · V3.1 悬浮窗 · REVIEW

dev/task-202，cs-overlay，基线 21548f64f7df0f3582ab2ebb0908e4d1ae38424e。按 3980c50b37aab23753a620f7fcb9529603041725 分别 git show 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。17 优先，HTML 仅静态参考。沿用 081 IClock、Domain、082 ManualClock 和 200 的展示接口与主题，未新增包或更改工程。保留 094 公开签名。

## 206 接线

在 UI 线程先构造 OverlayWindow(hostClock)，再 new OverlayPresenter(commands)，首次发布前 presenter.Attach(window)。Attach 使用窗口 Model 对应的 096 单调时钟，窗口沿用 16 ms DispatcherTimer。未 Attach 的构造不启窗，测试用重载 (DisplayCommands, IClock) 并手动 Tick。未接 presenter 的原窗口仍通过 ShellViewModel.Panel 展示。接入后只有 presenter 驱动窗口，宿主须在 094 端口失效时同步发撤销。关闭窗口终止 presenter，不重用。

- 206 负责确认会话、端口、序号和取消，首个有效结果提交后不得用迟答改写。核实来源、完整合法集合、证据和核验时间。用绝对截止最早值，发布 snapshot.At(clock.Now)。本卡再校验 At，按会话代次、序号及已撤销键拦截重放。无绑定的空快照表示解绑，再绑定需新代次。已撤销键不重新打开。撤销、失焦或隐藏后只接新决策。宿主在切源、停止、失效和操作时立即广播 Revoke 并更新连接等标志，旧端口的清空通知也应在上游丢弃。
- 204 注册热键，206 将共享命令映射至 ToggleLayout、ToggleVisibility、Hide，隐藏同时撤销旧端口。只读窗无按键注册或输入模拟。Opacity 采用 WPF 比例 (0,1]，未知或越界用 1。Place 接收物理坐标与 DPI，跟随目标、跨屏时由宿主重新提供。按目标显示器工作区夹取坐标，过大时缩小。默认 WS_EX_NOACTIVATE、WS_EX_TRANSPARENT、ShowActivated=False。原 SetThrough(false) 仍可用于显式拖动。
- 默认 390 DIP 紧凑，详细 540 DIP。对手无应答只留状态条。按对手席位和合法分歧合并信号，稳定刷新保留手动布局，新信号或键解除手动覆盖。应答优先且不可手动压缩。切换不修改绝对截止，倒计时为展示剩余时间。试打和历史不进入浮层。可为 ComparisonContent 另配独立 203 实例，详细时发送去试打的快照，其他状态发撤销。缺省使用内置候选列表，缺数据省略或标未知。
- 无新公共接口请求。只编译本树已有工程，无 201、203–206 类型依赖。首次 XAML 编译直接引用 TileFace 遇 MC3074，改由后台实例化原主题控件并装入 ContentControl，随后编译通过。

## 复现

Windows x64，SDK 10.0.405，net10.0-windows。在本树 dotnet 目录执行。

~~~powershell
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..) 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task202
~~~

锁定离线还原 4 工程。首次编译修复后测试尚未加入，筛选为空。加入合成测试首轮 13 通过，补测后及最终复跑均 16 通过、0 失败、0 跳过。VSTest 提示产物目录回退到用户私有临时目录。根目录执行 python scripts/manage.py check、git diff --check 和 git diff --cached --check。

| 验收项 | 合成证据 |
|---|---|
| 自动与手动布局 | 立直与分歧同帧只展开一次，重复保留收起，新立直、新分歧、新键恢复。缺参考、非法、不同键、迟答不触发 |
| 非本人巡 | 合法碰与过展开，无吃不补，窗口关闭撤销。普通对手巡、候选不全、缺手牌无旧首选 |
| 时序 | 4999 ms 切换重发后仍余 1 ms，5000 ms 清除。失焦、断连、停止、失同步、未确认、解绑、切源及旧序号回调均断言 |
| 内容 | 试打隔离、赤牌、三席风险和未知、依据、未见上限、进张、打点、顺位、理由、透明度及可选比较撤销 |
| 隐藏与位置 | 隐藏不自显，094 排队回调丢弃。静态读取 XAML 检查焦点和命中配置。四组纯坐标测试含负屏、缩放、溢出和小工作区 |

未启窗、未运行原型、截图或实测图像。未验证真实焦点、鼠标或触控穿透、计时延迟、拖动、混合 DPI、主题运行时加载、长内容可读性、全局热键或跨卡宿主接线。未读真实日志、接触实机、联网、查询账号额度、推理、全局测试、推送或发布。
