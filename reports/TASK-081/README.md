# TASK-081 领域模型和接口 · REVIEW

Windows x64，SDK 10.0.405，net10.0，System.Text.Json、ImmutableArray、xUnit。开发分支 dev/task-081，起点 53619f0，079/080 验收提交分别为 377ce554、44f177ee。合成基线 a505fbfccfe48917462103a1d20c98828f910412。未改工程、依赖、锁文件、Python 或夹具。

## 复验

在 cs-domain 根目录开始。下列源为子总控只读缓存，包写入当前树。关闭在线审计和工作负载更新。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Domain.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Domain.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原 Domain 和 Domain.Tests 成功。最终 Release 50/50，含 079 独立性测试 1 项，本卡新增 49 项，失败 0、跳过 0。初次编译 CS9107 已消除，最终无编译警告。VSTest 延续 079 的临时产物目录回退提示。未更改测试 SDK。

| 核对范围 | 输入与实际结果 |
|---|---|
| 基线完整性 | 按 manifest.json 读取 12 文件，核 SHA-256、分组条数、基线与全局唯一 ID，共 53 条。业务对照仅取下列领域字段 |
| 历史 v1 | contracts/example.json 分离 request、answer 并往返。domain 3/3，legacy、unknown 两个输出结构一致，bad_id 返回 decision_id。对象按键，数组按序，区分缺省与 null，无浮点宽容比较 |
| 关联形状 | sources 2 例两来源既有快照与动作，actions 5 例候选，state 3 例中已有事件和可用状态，match 7 例中非空参考，score 6 例输入状态与和牌动作。所检字段未发现差异。未执行枚举、还原、匹配或计分算法 |
| 非法数据 | 重复键、非整数版本、空或重复 ID、非法赛制、非法座位、错误手切/牌数约束、非法参考排序或概率、回答关联和未知字段均有校验。兼容 unknown、字符串事实、可空字段、缺省或未知风格回退 balanced、部分排序 |
| 本地时序 | 合成前缀、乱序、跨手局、隐藏摸牌、同编号换代及换源、错误参考源、历史、失同步、缺完整枚举、取消、4999 和 5000 ms 边界。模拟时钟、源与客户端只在 Domain.Tests，验证已取消时不发出请求及异步释放 |

## 下游签名表

命名空间 MahjongCodex.Domain。下表用 CT 表示 CancellationToken，IA<T> 表示 ImmutableArray<T>，VT<T> 表示 ValueTask<T>。与 System.Action 同名时可用别名。完整定义见 [V1](../../dotnet/src/Domain/V1.cs)、[动作和事件](../../dotnet/src/Domain/Moves.cs)、[快照](../../dotnet/src/Domain/State.cs)、[决策](../../dotnet/src/Domain/Decision.cs)、[会话](../../dotnet/src/Domain/Table.cs)、[端口](../../dotnet/src/Domain/Ports.cs)。

| 消费方 | 签名和职责 |
|---|---|
| 082 及通用 | State、Action、Event、Fact、Reference、Answer、Request、Observation 提供 FromJson(string)、ToJson()、只读 Json。ContractException.Code 提供拒绝短码。Tile(string).Code 保留赤牌，Base 合并赤五 |
| 083 | ITileMath.Calculate(IA<Tile>, int meldCount) → Shanten，Ukeire(State) → Efficiency |
| 084 | IWebTail.PollAsync(TimeSpan now, CT) → VT<IA<WebRow>>，ISyncGuard.Feed(WebRow, TimeSpan) → GuardResult，Desync()、Reset()。Data 由上游白名单清洗并持有独立 JsonElement，WebRow 不传决策 |
| 085 | ILocalWorker.AnalyzeAsync(TableSnapshot, CT) → VT<BoundReference?>，IAsyncDisposable。仅 SteamVision 完整可见前缀 |
| 086 | ICodexClient.AskAsync(Request, CT) → VT<Answer>。适配错误分类 AdapterFailure。Request.FromFixture 仅剔除 answer、deadline_ms。Request.Create(decisionId, state, actions, facts, reference, playStyle) 构建请求，ToJson 或 JsonSerializer.Serialize(request) 输出 v1。其他领域值用 ToJson |
| 087 | IRules.Enumerate(State, ActionWindow, IA<Event>) → LegalActions，Evaluate(State, Action, IA<Event>) → Score?。State.ValidateAction(Action) 检查结构与快照，Action.MatchSignature(string, IEnumerable<Action>) 只接受唯一匹配 |
| 088 | ISearch.Rank(TableSnapshot, TimeSpan deadline, CT) → IA<Candidate> |
| 089 | Event.Prefix(IEnumerable<Event>, int self) → IA<Event>。ITracker.Feed(WebRow) → TableSnapshot。非决策可缺 State，存在前缀时须给 selfSeat。局界、可信开局与前缀完整性由还原层负责 |
| 090 | IReplay.RunAsync(ITableSource, CT) → IAsyncEnumerable<Advice> |
| 091 | IDecision.DecideAsync(TableSnapshot, BoundReference?, CT) → VT<Advice?>。先验 IsCurrent、Accepts，缺有效参考禁止深度请求。Request.ValidateComplete(IEnumerable<Action>, bool requireFullRanking = false) 使用独立完整枚举，再 ValidateAnswer(Answer) |
| 092 | IMatcher.Feed(WebRow, TableSnapshot?, TimeSpan now) → BoundReference?，Cancel()、Reset()。AkagiLog 只绑定唯一 BotReaction |
| 093、096 | ITableSource.Session → TableSession，ReadAsync(CT) → IAsyncEnumerable<TableSnapshot>，DisposeAsync()。TableSession(TableSourceKind, long generation)，DecisionKey(TableSession, string decisionId)，BoundReference(DecisionKey, ReferenceSource, Reference) |
| 094 | IAdviceView.Show(Advice)、Clear()。AdviceSource 与 ReferenceSource 分开，牌局来源由 Key.Session.Source 读取 |
| 095 | IFrameSource.ReadAsync(CT) → VT<Frame?>，DisposeAsync()。Frame 仅本地，Observation 未知值保留 null。未运行采集或视觉验证 |
| 通用时间 | MonotonicClock(TimeProvider) 实现 IClock.Now → TimeSpan。共享同一起点，Seen、Deadline 为单调时间点，Elapsed 为时长。080 秒用 FromSeconds，毫秒用 FromMilliseconds，ts_ms 只供事件关联 |

## 兼容边界和未验项

- 业务 ID 为非空字符串，决策编号三段，末段 ASCII 数字。独立 Answer、Reference 输入也提前检查编号格式，旧 Python 单独构造时只查非空，关联请求后同样拒绝非法编号。状态整数和事件序号采用 Int32，本地代号和来源序号 Int64。概率上限沿用 Python 的求和余量 1e-6。v1 unknown 保留，不自行推断末局。
- 使用当前活动快照调用 IsCurrent(key, clock, token) 和 Accepts(reference, clock, token)。096 负责单源互斥、换代取消、清屏及释放，089 负责同步和前缀可信度，091 负责事实语义、超时与回退。会话、路径、原始行、帧及截止时间不进入 Request。共享端口只提供跨卡所需数据，模块内部细节由对应卡维护，签名扩展交子总控。
- 仅合成数据和内存模拟。未跑全局测试、下游模块或端到端流程，未接触实机、真实日志、账号、额度、网络、推理或发布。
