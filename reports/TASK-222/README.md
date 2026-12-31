# TASK-222 双赛制特殊动作对照

开发基线 ea3867005bfdc09d09b9fd6a5e221606fce6a7e0。Python 3.13.3 只读对照，C# .NET SDK 10.0.405，Windows x64。仅合成数据，未发现需修改生产代码的失败证据。下列结果限于列明的样本与证据条件。

## 定向复验

```powershell
dotnet restore dotnet/tests/WebFlow.Tests/WebFlow.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/WebFlow.Tests -c Release --no-restore --filter FullyQualifiedName~Task222
python scripts/manage.py check
git diff --check
```

还原成功。Release 87 通过，0 失败，0 跳过，测试约 4 秒。VSTest 提示未设 VSTEST_ARTIFACTS_DIRECTORY，使用临时目录，未改环境。开发时测试夹具曾因 LINQ Last 跳过前缀、ImmutableArray 断言选错重载、按东风固定序号处理半庄过荣而失败。已改为逐条推进、单项内容比较、按可荣检查点与立直状态推进振听。未放宽生产校验。

## 100、087、089、092 与扩展窗

开发时用 PowerShell 内联 `python -B -` 读取 src.web.scenarios.cases、opening、draw、discard、Stream 和 tests/TASK-105/casebook.py。未写 Python 文件。windows.json 每行一例，format 和 name 唯一定位。100 原始五例加选过、自家暗杠、加杠、普通荣和、自摸和岭上。用 Python Tracker 逐事件投影 web 状态，按明确给出的 Window、PassedWin.CLEAR、Events(first_draw, kan_win)、strict/waits 和 scoring_eligibility 枚举，Python Matcher 单次匹配后把首选记为 actions 的零基 pick。C# 对照完整 state、动作多重集及选中动作，去掉局部 id，仅消耗牌排序，保留赤牌、目标、摸切。下表每行东风和半庄各一例，括号为完整候选数。

| name | Python 预期 | C# 两赛制实测 | 差异 |
|---|---|---|---|
| chi | 吃座3的4m，耗0m、6m，另可普通五吃 | 赤五吃，3 | 无 |
| pass | 同一吃窗 none | pass，3 | 无 |
| pon | 碰座2的0m，耗两张5m | 碰，3 | 无 |
| daiminkan | 杠座2的0m，耗三张5m | 大明杠，3 | 无 |
| riichi | 摸切0m立直 | 立直，14 | 无 |
| ron | 座3加杠0m，原碰来自座1，抢杠1番役 | 荣和座3，2，抢杠成立 | 无 |
| ankan | 0m和三张5m自杠，无目标 | 暗杠，13 | 无 |
| kakan | 本人补0m，原碰三张5m来自座3 | 加杠，12，动作无目标 | 无 |
| ordinary | 座2舍8s | 荣和座2，2 | 无 |
| tsumo | 本人摸8s | 自摸座0，23 | 无 |
| rinshan | 白大明杠，翻7p，补摸8s | 自摸座0，11，岭上开花 | 无 |

22 窗均核对裸 Tracker 末行无决策、裸响应不绑定。只有测试显式提供完整证据后才构造 TableSnapshot。缺按钮或缺选中按钮报 buttons，响应窗振听未知报 passed_unknown，抢杠事件证据冲突报 win_unknown。过期恰至 5 秒、错耗牌、错目标或非法牌字段、重复响应均不绑定。赤五碰、明杠、立直、抢杠、加杠改普通五均被拒。另两例按 100 继续喂抢杠和至局终、赤五立直成立后拒绝手切并丢弃前缀。

## 226 复用

- tests/TASK-222/streams.json 含两赛制各两条独立流。每条 rows 依次按单行 JSON 写合成输入，保留原 ts_ms，accepted 为 1 起行号，按新增实时行验证。pon_after_reach 第 8 行绑定碰后手切赤五，座3扣千点、供托1、白被本人碰。repeat 第4、14行绑定不同决策的同一5m摸切，第13行旧响应和第15行重复均无绑定。Python Stream 与 C# Tracker + Matcher 一致。仅代表匹配，未测 Flow 展示。
- tests/TASK-222/windows.json 的 events 为独立 MJAI 前缀。最后事件作 trigger，reply 作 action，actor_id 为0。用递增时间封装事件与响应，勿把 state、buttons、pick、actions 等旁路期望写入日志。裸流末窗期望零绑定，不能把模拟按钮接入生产。前缀可能另有普通舍牌窗。
- casebook.json 仅快照。122–125 的 events 可作连续裸牌谱，勿把 annotations、终分、暗手依据当建议。文件读取、Guard、Flow、故障恢复与展示由 226 另验。无公共接口变更请求。

## 105 与 118

casebook.json 按 cases() 的原赛制、状态、窗口、过荣和 projection 固化 evaluate(case) 的动作与拒绝码。23/23 与 C# 一致，逐例期望见同名行。

| Python 样本 | Python 预期与 C# 实测 | 差异 |
|---|---|---|
| east-hit、east-side、half-east、south-hold、south-rise、east-extra、south-extra、west-end | 白刻直击1300，名次分别 2→1、2→2、2→1、2→2、4→3、2→1、2→1、2→1，依次终、终、进、终、终、延、延、终 | 无 |
| orphans、rob-closed、rob-added、pairs-red | 国士、抢暗杠、抢加杠、七对赤五均荣和或过 | 无 |
| rob-denied、no-yaku、pairs-river、pairs-miss、pairs-pass | 普通形抢暗杠、无役、牌河振听、错牌、临时振听均 no_decision | 无 |
| two-ready、same-next、wall-four、wall-three、short、locked | 前三可立直，余三、900点不可，已立直仅摸切9m | 无 |

118 的 east/south 九主题共18片段、31检查点，直接读取 checkpoints.expected。两赛制实际动作种类均一致。chi 检查吃后禁4和7、保留普通五，seat 对家不能吃，pon 后直接舍牌，kan 东风大明杠、半庄暗杠后补摸，orphans 国士抢暗杠，pairs 错张拒绝后赤五荣和，placement 吃和过三选，pressure 舍牌。pass 东风临时振听再摸解除，半庄立直过荣跨巡仍拒绝。过荣选择取自合成脚本的显式设定。

## 122–125 整场

直接读取各 matches/complex-NNN-01 至 04，无响应行。113 局、10785 事件逐行推进，Matcher 零绑定。按 105 ROOM 调用 Match.Resolve，逐局对下一局风、局号、庄家、本场、供托、起分，逐场对 final_scores。支付向量取合成记录，和牌先扣除已含供托再让 Resolve 发棒，未独立推断他家暗手或重算所有番符。

| 来源 | Python 逐场预期 | C# 实际 | 差异 |
|---|---|---|---|
| 122 | 5/5/9/9 局单家荣和 | 28次逐笔对应前一舍牌者、牌和支付 | 无 |
| 123 | 4/4/8/8 局，每场三种杠各一次 | 12次副露、翻宝、补摸、余量及岭上标记通过 | 无 |
| 124 | 6/5/10/10 局，流局5/4/9/9次 | 27次牌山耗尽、罚符、连庄轮庄和供托通过 | 无 |
| 125 | 5/6/9/10 局，南入1/2局、西入1/2局 | 各场首次达标终局且首位逆转 | 无 |

124 庄听依据仅取 reports/TASK-124 的合成听牌座位表。全听与全未听均零罚符，缺庄听证据返回 unknown。另以 Python src.rules.match.resolve 和 C# 同验两赛制末局 29900 延长、30000 达标终局、延长第四局庄胜不足三万硬上限终局、再下一风 outside_schedule。无差异。未运行全局测试、实机、界面、真实日志、服务、账号额度或推理。
