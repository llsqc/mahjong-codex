# TASK-092 网页建议匹配 · REVIEW

dev/task-092，cs-match 起点 110db3054fbc0220a3db9f9556eeada959a628a3。Windows，SDK 10.0.405，net10.0，xUnit 2.9.3，Test SDK 17.14.1。对照 080 固定 Python a505fbfccfe48917462103a1d20c98828f910412，旧 src/web/match 和 TASK-075 用例仅作只读参考。按 docs/12-web-contract.md、081、082、084、089 报告接入。

## 本树根目录复验

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES="$PWD/../scratch/packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=1
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/WebMatch.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/WebMatch.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

8 工程锁定离线还原成功。仅 WebMatch.Tests，最后两次 Release 均为 48 通过、0 失败、0 跳过。初加 Guard 联测时误用 Op 导致 CS1061，已改用 081 Operation。VSTest 提示回退到用户临时产物目录。无工程、依赖或锁文件变更。

| 验证 | 预期与实际 |
|---|---|
| EveryRow 7 项 | 082 Fixtures.Load、ManualClock 和 089 Tracker。东风、半庄各 14 行同牌已决、13 行未决，另先到 5 行、非法及到期各 4 行。逐行精确对照 decision_id 和 reference（含 null、action_id、ranked 顺序），67 行 5 次参考，差异 0 |
| 等待与时序 24 项 | 先到 499/500 ms、重复不续期、冲突关闭、隔行与局界失效、取消、历史、过期、时钟倒退、乱序、跨代、换快照及来源、座位和赤牌精确匹配，截止前一 tick 有效 |
| 动作 9 项 | 非法坐标和缺项等 6 项均拒绝，合成立直区分唯一和歧义，复用 sources.pon_hanchan 经 Tracker 碰白后选中赤五手切 |
| 同牌 7 项 | 取消保留已配对证据。早到等于本次摸牌戳有效，早一毫秒不消耗新窗。新摸牌不晚于上次配对、缺本人舍牌、旧编号、前次未决或已重置均拒绝 |
| GuardReplayRebuildsWithoutReissuing 1 项 | 实例化 084 Guard、089 Tracker，合成开局四行同代重复均 Drop，换代 reset 后重放只重建，参考由 1 次降为 0 次 |

## 093 组装

MahjongCodex.WebMatch.Matcher() 实现 IMatcher，单流串行。084 Guard 先检查每行，Drop 跳过，Apply 按 row with { Live = row.Live && gate.Allow } 传递。每个事件先送 Tracker，再把事件和此次快照交 Feed(row, turn, now)。无 Key 可传 null。响应不送 Tracker，沿用同一个不可变快照实例，重新构造即使同编号也拒绝。返回非空时来源 BotReaction，仅首选一项。下游仍核验当前 Key、Accepts、取消与剩余时限。

- 窗口切断调用 Cancel，下一事件自动撤销旧窗。先到缓存按触发及座位最多 32 键，限下一事件且 Seen 后严格小于 500 ms，按 Feed 惰性清理。冲突不选，序号跳跃清在途，因此上游丢弃重复行造成跳号时可能少给参考。触发行截止最多 Seen 加 5 秒，ts_ms 只用于配对。
- 文件 Epoch 与 TableSession.Generation 分开检查。局界清手局记录。换源、换会话、失同步须 Reset 并丢弃旧回调，可信开局新建 Tracker。同流 Guard 保留去重记录，异常时 Desync。WebRow 无独立会话标识，跨流复用相同 Epoch 时必须由调度层隔离。重放识别依赖 Guard。
- 仅信任 084 白名单和 089 完整合法窗口。081 快照不携带额外标记或独立 ActionWindow，依赖 Tracker 只对可决策事件给 Key。089 当前开放本人摸牌及吃碰后窗口，未逐项复验旧 075 对手抢杠、和牌及全部副露组合。未执行旧 Python、全局或其他测试项目。仅合成内存数据，未接触实机、真实日志、网络、账号、额度、采集、worker、推理或发布。未验 093 端到端与性能。
