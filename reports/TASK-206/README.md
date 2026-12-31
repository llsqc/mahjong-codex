# TASK-206 V3.1 接线与离线验收

REVIEW · dev/task-206 · cs-ui · 基线 1ba69a45de8d140e6d0b3146f20d7a102981b775

按 3980c50b37aab23753a620f7fcb9529603041725 逐项 git show 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。以 17 为准，未运行或打包原型。牌谱接口依据 c164f2c1eeb41d75f614031858df0dfd7e80e899 的 docs/18-demo-records.md。核对迁移 README、sources、200 冻结报告与 200–205 交接。仅改 App 入口、OfflineHost、App/UI、定向测试与本卡文档。

## 实际路径

| 环节 | 连接与限制 |
| --- | --- |
| 入口、200、201 | App.OnStartup 保留 x64 自检和旧 StartupPolicy 接口。创建单调时钟、原 OverlayWindow.Model、096 OfflineHost.AttachDisplay、共享命令和三页 MainPanelWindow。先 Attach 悬浮窗再广播。两种确认仅提示禁用，不注册来源，传输工厂拒绝创建连接。偏好不授权启动。 |
| 094、096、089 | PollAsync 以宿主修订序号隔离日志轮换，ObserveAsync 用结构化合成观测。两者经 Begin 和 Deliver 沿用 ShellViewModel 当前端口。只在 094 接受结果发出通知后发布，复查 096 Session、ActiveKey、状态对象、焦点、暂停、令牌、序号、同步和期限。清屏在释放源之前。16 ms UI 定时器与每次发布重新校时，实际调度精度未测。无决策的同步局面可显示状态，失效旧巡不重放。 |
| 088、203 | 后台 Search.Analyze 只接 complete 的同动作 Current，保留向听、改善牌和未见上限。Defense.Facts 按动作、座位、精度分别接 risk.exact、defense 和 risk.estimate。上对下为本人加 3、2、1 模 4。撤销取消后台计算并丢弃迟到结果。比较控件独立两份，试打只更新主面板 Trial。 |
| 091、202 | 原样接已核验 Advice 的动作、来源和理由。Reference 经 Accepts、合法排序首项、来源校验。Cloud 和 Akagi 在同一端口重新核验时记录本地单调时刻，不用 Elapsed 充当时间戳。089 日志截止固定为 seen 加 5 秒，视觉用 096 校验的 seen 和源截止。按 091 对至少 3 秒窗口的 Cloud 预留 1.5 秒，队列迟到保守不展示。兜底不补 Cloud。202 处理应答优先、立直、合法分歧、基础布局、临时覆盖和显隐。 |
| 204 | 使用 DesktopSettings.Load / SavePreferences，同步保存成功才发布。未指定路径，入口选用当前用户 LocalApplicationData 下 MahjongCodex/settings.json，测试仅写本树 scratch。损坏配置保留。EnableShortcuts 需显式注入，换键冲突回滚，编辑期间禁用，撤销释放，释放失败暂停快捷键。入口无系统注册器。 |
| 090、205 | DesktopSession.ReviewAsync 接收独立合成 events。ReplayIndex 每场分配独立正代次、AkagiLog 会话、模拟时钟。逐个裸事件从 1 构造 WebRow 并枚举 Simulation.ReadAsync，按 (match_id, snapshot.Sequence) 映射 HistoryKey，开局含连庄逐次计数，局内有效决策从 1 计数。留存当巡 State、原 Legal 顺序，实打仅取同局可见前缀的下一本人动作并完整匹配。无首尾的片段拒收。只在调用方按 ByTrigger 旁路查询注释，事件内 annotations 拒收。选择不触发决策，历史与试打不发给悬浮窗。入口不注册回放数据源。 |

## 复验

Windows x64，SDK 10.0.405。在 cs-ui/dotnet 运行以下 PowerShell 命令。

~~~powershell
$env:NUGET_PACKAGES = Join-Path (Split-Path (Get-Location)) 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet restore tests/App.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task206
~~~

锁定还原 17 工程，Release WPF 编译通过。添加用例前编译探测无匹配。首轮 3 通过、10 失败，测试内 Select(Feed).Last() 跳过开局，改为顺序物化后 13 通过，补测后最终 20 通过、0 失败、0 跳过。VSTest 提示产物目录回退到用户临时目录。根目录 python scripts/manage.py check、git diff --check、git diff --cached --check。

- 双来源 × 双赛制 4 例，手动布局、试打、分歧、重复与到期。三家立直、对手回合、完整过牌窗口及失同步 3 例。结构化 088 证据 1 例。
- 096 实际绑定、轮询合成日志、切到空订阅的模拟视觉观测、失焦、切回和停止 2 例。无真实帧，未调用 worker。旧端口、取消、临界超时、非法参考、不完整集合、活动键失效、比较页和隐藏隔离 5 例。
- 两种赛制各一组合成回放，含连庄、真实事件对应的实打、旧选择和截断负例，注释隔离 1 例。设置持久化及损坏保护、内存键冲突回滚 2 例。

## 缺口与后续

- 089 当前仅部分本人动作开窗，093 无完整对手特殊应答流。应答用合成完整 Legal 验证，未声称自动识别。无独立操作时钟，倒计时限于源决策截止。无可靠逐候选打点范围、顺位目标、参考独立理由、被拒原答或双方原始独立核验时刻。未知值保留为空。091 结果用合成类型直接投递，未实跑推理。
- 090 仅接有序事件回放，未生成或导入 115–121 牌谱，未验 20 场、完整牌谱业务合规或 118 partial。无历史推荐、来源和理由时不造值。无合法匹配的实际动作不填，空局无单独目录。未注册文件导入或生产来源。
- 未启窗、运行 HTML、截图、采集、验证实际资源加载、穿透、DPI、焦点、键盘或全局热键。未读真实日志、操作游戏、联网、查账号额度、推理、跑全局测试、发布或推送。
- 097 在验收合入的基线上复核本表，分别统计 088 后台耗时和取消、回放与 UI 广播、模拟链、内存及冷启动的样本量、P50/P95、失败率及差异。窗口和实机另待授权，不能由本卡通过数推算。
- 098 在 097 后核对 win-x64 入口、Desktop 字典与控件、许可、依赖锁和真实入口禁用。排除原型、scratch、测试牌谱、凭据和 Python 运行时。隔离测试配置，升级 v2 前保留 v1 副本，回退不覆盖用户配置。本卡未制作候选包。
