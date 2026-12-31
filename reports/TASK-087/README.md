# TASK-087 规则和计分 · REVIEW

开发树 cs-score，dev/task-087 起点 2514c57ff831b39111c0e024a432f56ff1faeb4e。080 合成基线 a505fbfccfe48917462103a1d20c98828f910412。使用 081 Domain、082 Parity 和 083 Tiles。Windows、.NET SDK 10.0.405、net10.0、xUnit。未改公共工程、锁文件、依赖、Python、夹具或看板。

## 复验

从本树根目录开始。包源为子总控只读缓存。锁定还原 5 个项目成功。最终两轮 Release 各 66/66，失败和跳过均为 0，无编译警告。VSTest 提示未设置 VSTEST_ARTIFACTS_DIRECTORY，回退至用户临时目录。

~~~powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Scoring.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Scoring.Tests --no-restore -c Release
dotnet test tests/Scoring.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
~~~

## 合成证据

| 来源 | 覆盖和结果 |
|---|---|
| 080 + 082 | Fixtures.Load 校验清单。ParityTests 逐字段核 rules 3、actions 5、score 6，14/14 一致。检查动作 ID、顺序、实体消耗牌、听牌、振听、完整性与拒绝短码，役种顺序、番符、役满、三种宝牌、基本点、本场支付、供托和无役 null。另对两条 sources 的两路现成快照，各复算碰后 11 个舍牌，四组顺序均一致。未执行来源还原 |
| TASK-015 test_match | MatchTests 覆盖两赛制共 20 个局次 × 5 种结果，检查点棒守恒、庄位和本场。另测延长、连庄、终局上限、突然死亡、庄家和止与听止、同分先后、供托先后、破产与未知参数 |
| TASK-018 test_actions、test_cross | ActionTests 覆盖吃牌方向、赤五组合、碰杠、四杠、食替三档、立直分数与余牌、同牌摸切手切、立直暗杠听口变化、加杠、国士抢暗杠、过和与自河振听、被鸣赤牌、信息缺失、无役、断序与旧窗口，交叉检查 083 舍牌 ID |
| TASK-019 test_score | ScoreTests 覆盖庄闲荣和自摸、本场、赤里宝牌、上限阶梯、复合役满、副露、暗刻、杠、七对与普通形择优、边嵌单骑、事件与未知输入。固定种子 19 做 25 次手牌置换，1901 做 96 次牌形与 083 向听交叉检查。随机序列为 .NET 生成，未声称与 Python 逐张相同 |

原测试按场景和断言移植，未运行旧测试套件。初次仅编译空测试工程，未计入通过数。补动作测试时修复测试辅助方法与 Tiles 命名空间重名。首次包含动作组时 61/62，自拟 RiverAndCalledRed 只列一种吃法。下列只读合成复算确认河振听为 True，依次为吃 1m+3m、吃 3m+4m、跳过。已改自拟断言核两组实体消耗牌，未改基线。未解释差异 0。

~~~powershell
python -B -c "import sys; sys.path.insert(0,'tests/TASK-018'); from test_actions import READY,react,yes; r=react(READY.replace('4m 5m','3m 4m'),'2m','chi pass',own=[dict(tile='0m',called_by=1)],melds=[[],[dict(kind='pon',tile='0m',target=0,consumed=['5m','5m'])],[],[]],eligible=yes); print(r.river_furiten,[a.signature() for a in r.actions])"
~~~

## 下游约定

- MahjongCodex.Scoring.Rules 实现 IRules，默认采用原网页 web / strict / waits，立直至少 4 张、1000 点。其他已确认配置传 ActionRules。只消费 Complete 为真的 LegalActions。Buttons 默认数组表示未知，空数组表示已确认无特殊按钮。手牌用 083，听口逐种尝试前扣除自家副露已占张数，自河包括被鸣牌。
- Enumerate 的非空前缀应完整且截止当前窗口，按 Event.Prefix 验顺序和隐私并核末事件。稳定手牌期间回看过和，副露导致历史听口不明时保守返回 passed_unknown。空数组按独立合成快照处理，历史完整时假定无先前过和，不能以空数组代替缺失的实时历史。若有明确过和状态，请用 Inspect(state, window, passed, events)，例如 080 clear 与 temporary 的状态相同，靠 passed 区分。事件不明传 null，可能和牌时返回 win_unknown。过和状态用 Decline 和 OwnDraw 推进。
- Evaluate 仅计算单家和牌，窗口和振听由 Enumerate 负责。非空前缀推导首摸、杠和等事件，空前缀无特殊事件证明，余牌为零按末张。HasYaku 可独立于宝牌和支付判断。081 无里宝指示牌，立直缺里宝时 Evaluate 返回 null，不把未知当零。已知时用 Rules.Settle(state, win, events, ura)，返回役种明细或无役 null，缺必需信息抛 ContractException。无须改共享接口即可使用上述模块入口。
- Match.Phase 和 Match.Resolve 接受明确赛制与房规，未知时提供短码。先应用 Score.Deltas（含本场、不含供托），再用结算后快照调用 Resolve 一次，避免重复发放供托。延长局数不含连庄。多人同时和牌不在原单家接口范围。
- 仅离线合成数据。未测实机、真实日志、网络、账号、额度、推理、全局测试、下游联调、性能或发布。
