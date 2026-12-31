# TASK-088 搜索与风险 · REVIEW

dev/task-088，cs-search 起点 2514c57ff831b39111c0e024a432f56ff1faeb4e。Windows，SDK 10.0.405，net10.0，xUnit 2.9.3。仅本树离线验证。081 端口和领域值、082 ParityAssert / ManualClock / Fixtures、083 TileMath 均直接引用。未改工程、锁文件、公共契约或旧 Python。

## 复现

从 cs-search 根目录开始。已提交合成期望，独立复跑 C# 不需要重新导出。若需验证导出可重复性，在根目录执行 `python -B tests/TASK-088/export.py` 后比较 synthetic.json 的 SHA-256。两次导出相同，为 AC1877939C98E60B8109DAD5BCBD12CCA70050361DCF7B84A16E11760D2CD3A2。已确认 src/domain、src/mahjong、src/rules/match 与 080 基线 a505fbfccfe48917462103a1d20c98828f910412 无差异。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Strategy.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Strategy.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

还原成功，最后两轮各 16/16，失败 0，跳过 0。VSTest 提示未设 VSTEST_ARTIFACTS_DIRECTORY，回退至临时目录。最初仅编译时尚无测试，首次加载 10 个用例时夹具定位少上溯一级，修正后全部通过。未通过修改期望排除差异。

## 对照证据

080 无搜索组，tests/TASK-088/export.py 仅用合成状态、候选和可见事件生成增量样本。用 Python lookahead.search 原始结果及其 _order 对当前形排序。下表冷搜的上限除 partial 为 36 外均为 500000。热命中探测为 0，逐项核对其余字段。未完成的动作不进入前缀，预算中止不缓存。

| 场景 | 巡数 | 探测 | 完整动作顺序 |
|---|---:|---:|---|
| ties 同种手切摸切和立直 | 0 | 175 | d r z a q |
| walls 筋与三、四枚壁 | 0 | 165 | d r z a q |
| open 多副露、暗杠、未知庄闲与指示牌 | 1 | 280 | d r z a |
| partial 预算耗尽 | 0 | 36 | z，仅已完成前缀 |
| locked 立直锁定 | 2 | 1258 | q |
| free 未知余牌、自由选择 | 2 | 14013 | z |
| fixed 四暗杠与实体牌上限 | 2 | 2048 | f |

- 020、034 的 defense_facts 和 risk_facts 合计 198 项，逐键核对动作、座位、精度、完整中文证据与估计文本。覆盖立直后通过、单个 pass 不关闭窗口、牌河冲突、赤宝与宝牌、筋壁和打点情景。危险度是序数估计，不作概率。
- 058、061 的 7 组逐项对比状态、预算、当前牌形、247 个摸牌分支、497 个后续选择，含排序、向听、未见余量和赤牌身份。无浮点容差，差异 0。另测 174/175 边界、零预算、时钟到期、进度回调取消、反序热缓存、混合动作、历史与不完整窗口、换代换局、工作线程版本替换和关闭。
- 031 用 080 的 ukeire.red_quota 和 ukeire.called_once，核对实体摸牌序列。IRules 仅用本地替身，核对当前响应、实际摸牌和余牌数、动作重新绑定拒绝、取消、过期和旧版本拒绝。
- 033 按 Python scenarios 比对四家 16 种自摸或荣和情景，每种 3 档，共 48 次支付和局界结果，含同分优先级、供托、本场、连庄、延长与结束。另测默认阶梯、结算和拒绝供托不符。以上样本未解释差异 0。旧测试未全量移植或执行。

## 交给 091 与子总控

- MahjongCodex.Strategy.Search(clock, maxProbes, capacity, reds) 实现 ISearch。默认上限 500000 次、缓存 4 项，生产调用方可显式配置。仅对同步、实时、完整合法集合计算，使用传入截止与窗口截止中较早者。Rank 取消抛 OperationCanceledException，预算不足、超时、无效窗口返回空，禁止将前缀当完整建议。Analyze 或 Lookahead.Evaluate 提供状态和完成前缀。SearchPool 可显式启动后台版本搜索，DrawCache 预计算需独立递增版本，切源释放实例。外层仍需在使用前复核当前版本和截止。
- 旧 rank 是和牌顺位，未定义全动作效用。Rank 将旧 _order 用于舍牌和立直，向听升序、未见数降序、改善种数降序、实体牌码序，同键保持调用顺序。其他动作保留原位置。分家风险随候选输出，不自定攻守权重。缓存仅存完整结构，事件事实按本次可信前缀重算。未完整前缀只用快照。
- 081 Score 缺基本点和供托，Placement.Settle 由调用方另传 basic、pot 并核支付。WinRules 只投影单人和牌所需规则。IRules 未暴露旧 passed、eligible 独立参数，DrawCache 依赖调用方绑定规则上下文并在变化时换版本，实际摸牌重新枚举。未改公共签名。
- 已有固定组时，每个新牌形经 State 快照调用 083 Calculate(State)，保留四枚限制，存在序列化开销。建议后续性能验收评估带固定组的直接计算重载。未验实际 087、089、091 组装、全链路性能或真实环境。未接触实机、真实日志、网络、账号、额度、推理、全局测试、推送或发布。
