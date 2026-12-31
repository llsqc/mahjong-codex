# TASK-082 跨语言对照工具 · REVIEW

开发树 cs-parity，dev/task-082 起点 ff0ca45。Windows、.NET SDK 10.0.405、net10.0、xUnit 2.9.3、Test SDK 17.14.1。Parity 只引用 Domain 和标准库。080 Python 基线 a505fbfccfe48917462103a1d20c98828f910412，081 契约见[接口表](../TASK-081/README.md)。

## 复验

在工作树根目录执行。最后两次 Release 均通过 18/18，失败和跳过均为 0。无编译警告，VSTest 提示未设置 VSTEST_ARTIFACTS_DIRECTORY，使用用户临时目录。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Parity.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Parity.Tests --no-restore -c Release
dotnet test tests/Parity.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

## 下游用法

测试项目使用 MahjongCodex.Parity。Fixtures.Load() 从测试输出目录向上找 migration/fixtures，也可显式传目录。固定 080 清单原始 SHA-256 为 4051af94537b3df14e9a18838cef924999b84e034bfc33d7447c16bec733e021。基线变更须复核清单后更新摘要。建议每组测试只加载一次。

```csharp
var sample = Fixtures.Load()["domain.bad_id"];
var error = Assert.Throws<ContractException>(() => Request.FromFixture(sample.Input.GetRawText()));
sample.AssertExpected(JsonSerializer.SerializeToElement(new { error = error.Code }));
```

- FixtureCase 提供 Id、Module、Input、Expected。对局部字段用 ParityAssert.Equal(id, expected, actual)，两个值均为 JsonElement。ParityException 暴露 CaseId 与 Difference(Path, Expected, Actual)。FirstDifference 返回首差或 null。诊断含合成值，仅供离线测试。
- Normalize 输出紧凑 JSON。对象按序号字符串比较排序，深度优先，数组保序保重，缺项标为 <missing>。重复键或未定义根值抛 JsonException。数字按精确十进制值比较，1 与 1.0 相等，整数格式等协议限制另交 Domain 校验。枚举由调用方投影为协议值，Domain 对象取 Json，显式集合先用 SortedSetValues 排序。不得将动作或排名转集合。
- ManualClock 实现 IClock，单线程手动推进。起点默认零，可传 TimeSpan.FromSeconds(10)。AdvanceBy 增量，AdvanceTo 绝对值，允许相等，禁止倒退。事件 ts_ms 独立。无真实定时器或任务调度。

## 证据边界

- 清单 12 文件、53 条，核摘要、数量、模块、基线、全局唯一 ID。重载并重复规范化全部 expected 无差异。仅验证夹具和工具。
- 实际调用 081 Request、Answer 复验 domain 3/3，含 bad_id 的 decision_id。另拒绝 deadline_ms、answer 和未知字段，显式 null 仍检测为多余字段。
- sources 两赛制各一例。核合成日志开局分数、场风、赤牌、末条碰白事件与结构化视觉输入的对应关系。用 Domain 解析视觉状态并校验各 11 个导出动作，对比两路完整导出窗口及动作顺序，差异 0。未实现或执行事件还原、合法动作枚举或建议计算。
- 故意变异均命中预期首差，重复定位一致。另测重复键、特殊键、数组长度、类型、超大整数、极小数、时钟边界。无未解释差异。

| 样本 | 变异首差 |
|---|---|
| actions.calls_red | $.actions[0].consumed[0] |
| score.ron_red_east_only | $.deltas[1] |
| sources.pon_hanchan | $.SteamVision.actions[0].id，另测 $.AkagiLog.state.melds[1][0].target |
| sources.pon_east_only | $.SteamVision.state.hand[3] |
| domain.legacy、domain.bad_id | $.request.deadline_ms、$.error |

仅合成数据。未运行其他卡或全局测试，未接触实机、真实日志、视觉采集、网络、账号、额度、推理或发布。计分和动作变异只验证差异定位，业务复算留给后续模块。
