# TASK-200 · V3.1 展示契约与主题 · REVIEW

开发树 cs-theme，dev/task-200，基线 fa9138cd225d01550d0e878f5c71f8551fe69de4。按 3980c50b37aab23753a620f7fcb9529603041725 逐一 git show 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。17 优先，HTML 仅静态参考。核对 201–206、085、088–096 与现有 Domain/Desktop/App。未改变旧签名、工程、包或锁文件。

## 冻结给 201–205 的调用面

程序集 MahjongCodex.Desktop。共享类型在 MahjongCodex.Desktop.Presentation，牌面在 MahjongCodex.Desktop.Theme。精确构造参数见 [快照](../../dotnet/src/Desktop/Presentation/DisplaySnapshot.cs) 和 [端口](../../dotnet/src/Desktop/Presentation/DisplayPorts.cs)。只依赖本卡及原有工程。不要分别定义同名模型或引用兄弟卡类型。

~~~xml
<UserControl xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:theme="clr-namespace:MahjongCodex.Desktop.Theme;assembly=MahjongCodex.Desktop">
  <UserControl.Resources>
    <ResourceDictionary Source="/MahjongCodex.Desktop;component/Theme/V31.xaml"/>
  </UserControl.Resources>
  <Border Style="{StaticResource V31.Panel}">
    <theme:TileFace Tile="{Binding Turn.Primary.Action.Move.Tile}" Mark="Primary"/>
  </Border>
</UserControl>
~~~

Desktop 内同程序集编译时用 xmlns:theme="clr-namespace:MahjongCodex.Desktop.Theme"。示例 DataContext 为 DisplaySnapshot。TileFace.Tile 接受 Domain.Tile?，Mark 接受 TileMark.None / Primary / Candidate。默认 44 × 72 DIP，可调 Width/Height。牌值由中文数字和花色或字牌表示，赤五有明文，null 显示未知牌。TileLabel.Describe(tile, mark).Name 同时用于自动化名称和提示。不可交互，需要试打时由外层按钮承载命令。过、暗杠等无单牌动作请按 Kind 显示文字及 Consumed。字典仅具名资源，V31. 前缀下有 Canvas、Card、Ink、Felt、Muted、Line、Gold、Blue、Red、Font，文本 Body、Title、Heading、Caption，容器 Panel 和 Button 样式。牌面自带字典，无 App 全局依赖。

下表是后续各卡应提供的入口约定，200 仅提供公共类型。每个入口实现 IDisplaySink.Present(DisplaySnapshot snapshot)，在 UI 线程整份替换，空快照也必须刷新。构造参数仅使用公共类型。命名空间均相对 MahjongCodex.Desktop。

| 卡 | 入口约定 | 消费与责任 |
|---|---|---|
|201|MainPanel.MainPanelWindow(ViewSlots slots, DisplayCommands commands)|三页及确认目标，ContentControl.Content 分别承载 slots.Comparison、History、Preferences。全部可空，缺失时折叠，独立测试用 new ViewSlots()。Position.Hand 已含 Draw，只分离一次。试打改 Trial，恢复清空。|
|202|Overlay.OverlayPresenter(DisplayCommands commands) 实现 IDisplaySink，保留原 OverlayWindow 与 ShellViewModel 构造及成员|由 presenter 在正式组装时接入原窗口，独立状态策略可无窗口测试。只读 Turn.Primary，忽略 Trial 和 History。需要复用比较页时另建实例通过可空 object 属性 ComparisonContent 注入。|
|203|Comparison.ComparisonView(DisplayCommands commands)|UserControl，按 Trial 或 Primary 定位 Turn.Candidates，列出 Risks、Improvements、PointsRange、PlacementGoal。比较 Turn.Codex 和 Akagi，显示 ChoiceReason。|
|204|Preferences.PreferencesView(DisplayCommands commands)|UserControl，DisplayPreferences 是无路径投影。草稿、验证、配置迁移、快捷键注册释放和仅页内预览归 204。保留 DesktopSettings、SettingsViewModel、SettingsWindow。|
|205|History.HistoryView(DisplayCommands commands)|UserControl，只读 History 与 SelectedHistory。HistoryKey(Generation, HandInstance, Turn) 使用脱敏局实例序号区分连庄。历史数据不回写实时。|

DisplayCommands 全部为可空 ICommand，缺失时隐藏或禁用。ConfirmTarget 参数为待确认 TableSourceKind，具体目标由宿主单独确认。SelectTrial 传 TrialSelection(Key, Action)，SelectHistory 传 HistoryKey，SavePreferences 传已验证 DisplayPreferences。Stop、ToggleLayout、ToggleVisibility、Hide、ResetTrial 无参数。没有出牌、按键模拟或推理命令。设置默认布局 Compact，键 V/H/Esc。未知值 null，空数组表示已知为空。

## 206 组装顺序与撤销

1. 在 App/UI 创建共享命令，注入上述三个页控件，按 new ViewSlots(comparison, preferences, history) 传给主窗。悬浮窗若复用 203 需第二个控件，禁止一个元素挂两处。维护各 IDisplaySink 列表。沿用 096 单调 IClock 和 UI 队列，保留实机禁用。整合测试注入假 sink，勿创建窗口。
2. 以 096 当前 Session、ActiveKey、Snapshot 与 094 当前端口为准。先核实代次、递增 Sequence、焦点、连接、目标、Live、Sync、取消令牌和 TableSnapshot.IsCurrent。重复序号不新开端口，结果回调须匹配当前端口与键，显示后不再覆盖。参考额外校验 Accepts 和首项。旧代次或旧端口直接丢弃，不得清空新巡。更高序号先撤旧。DisplaySnapshot 是值对象，不替代这层状态机。
3. 填 Position、Session、Sequence、Sync、Live、Focused、Connected、TargetConfirmed、Status。Turn 用 DisplayTurn(Key, Deadline, Legal, IsSelfTurn, ...)；只装入同键已核验数据。Deadline 固定取源截止、首次机会加 5 秒及已知操作期限最早者。VerificationDeadline 为更早的核验界限，VerifiedAt 用同一单调原点，绝非 Advice.Elapsed。未知核验时间不填双方建议。没有更早限制时才省略 VerificationDeadline。
4. 每次提交或到期调用 snapshot.At(clock.Now) 后再 Present。仅完整合法集合、已知暗手、当前键和及时结果入场。Allows 核对 ID 和动作，SameMove 比 Kind、实体牌码、Target、Tsumogiri 和保留重复数的无序消耗牌。HasDisagreement(now) 要求 Cloud 与 Akagi 来源正确、同键、各自合法及时且动作不同，缺一方不触发。试打使用 with 更新 Trial，绝不改 Primary。仅宿主认可的证据可以入模，UI 不从文案推断。
5. AutomaticMode(now) 给出基础优先级。未就绪隐藏，失效清巡后只留状态，合法应答优先于对手回合收缩，普通本人巡按偏好，任一对手立直或合法分歧展开。202 负责合并触发、手动收起保持、新信号或新键重置、显隐和定时。切换布局不改截止。停止、断连、切源、失焦、暂停、失同步、隐藏、本人操作或关闭时先丢弃旧端口并广播 Revoke()，同步更新状态标志，再取消释放。Revoke 清 Position、Turn、Trial，保留偏好和独立历史。恢复不得重新投递旧对象。窗口关闭或到期即清 Turn，禁止自行抢焦。

## 已有业务字段与缺口

| 字段 | 证据与边界 | 206 处理 |
|---|---|---|
|牌局来源、状态、目标|096 Session/Snapshot/ActiveKey，094 Focused/Paused/Hidden。095 无真实选窗或识别链|连接与确认由宿主提供，不能从进程猜测。Steam 仅结构化合成观测。|
|局况、手牌、摸牌、三家立直和牌河|089 State 的 MatchFormat、RoundWind、RoundNumber、Honba、Sticks、Scores、Hand、Draw、Riichi、Discards 等允许未知|直接投影。上、对、下分别为 Self 加 3、2、1 模 4，立直未知不当未立直。|
|回合、应答和倒计时|TableSnapshot 有 Legal、Deadline，无独立 ActionWindow 或操作时钟。089 Tracker.Context.Window 同次可取，092/093 未覆盖所有对手特殊窗口|有证据才设 IsSelfTurn，吃碰大明杠荣和过取完整 Legal。不可补按钮或把预算当操作时间。|
|向听、改善明细、未见上限|088 Search.Analyze 完整 Projections 按 ActionId 取 Current.Shanten、Unseen、Improvements。Rank 的 ukeire 文本不含结构明细|宿主复用已核验投影。缺时留空，不解析文字或假定剩余牌墙数量。|
|三家风险及依据|088 Rank 的 defense、risk.exact、risk.estimate 按座位及动作 ID 区分，非舍牌可无事实|保留估计标签，分别映射 RiverEvidence、Text、Estimate，无统一数值等级，不造概率。|
|打点范围、顺位目标|089 Summary 有假设，091 终局事实有条件，Advice 无统一逐候选区间或目标|只接同动作明确核验的文本，否则留空。|
|首选与双方来源|091 Advice 有 Key、Action、Source、Reason、Reference。网页用 092/093 BotReaction，视觉用 085 LocalWorker 且须可信完整前缀|096 只向 094 投递，需在合法提交处保留类型化结果。不得从 AdvicePanel 反解析。缺参考只允许已核准 Offline。|
|双方理由、核验时间、分歧|Reference 给动作 ID 和排序，缺独立理由。093 返回终态，缺被拒原答和双方独立核验时间|在可信边界取证，按合法 ID 找动作。超时兜底不补 Codex，不能伪造参考理由、时刻或选择原因。|
|设置|094 v1 仅路径、模式、风格、时限，缺持久化来源、赛制、布局、透明度及热键|204 扩展兼容配置，206 只发布无路径偏好。保存不等于启动。|
|逐巡复盘|090 Review 仅原合法序列的索引、来源、结果和耗时等，096 ReplayAsync 仅报告，缺当巡手牌、稳定局键和理由|另存同巡脱敏快照及原合法顺序，实际动作由后续已证实事件提供。无记录留空，严禁用建议代替实打。|

## 复现与结果

Windows x64，SDK 10.0.405，net10.0-windows，xUnit 2.9.3。自本树 dotnet 目录执行。

~~~powershell
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..) 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task200
~~~

离线还原 4 工程，WPF 编译成功。首轮 11 通过，补充参考与候选校验后 12 通过、0 失败、0 跳过。仅合成内存数据及本树字典 XML。37 种牌码、未知牌与标识，缺值、默认布局、三席立直、应答、试打隔离、过期与失效、合法分歧、赤牌和消耗牌参数均符合预期。VSTest 提示产物目录回退到私有临时目录。根目录 python scripts/manage.py check、git diff --check、git diff --cached --check。

未运行 HTML、窗口、截图、实际可访问性读取、焦点/穿透、DPI、全局热键、真实日志、实机、网络、账号额度、推理、全局测试、发布或推送。资源运行时加载、界面效果与 201–206 接线尚未验证。
