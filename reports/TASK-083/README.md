# TASK-083 基础牌效 · REVIEW

cs-tiles，dev/task-083，起点 677a114。Windows、SDK 10.0.405、net10.0、xUnit 2.9.3、Test SDK 17.14.1。080 合成基线 a505fbfccfe48917462103a1d20c98828f910412。当前树 src/mahjong 下 shanten、ukeire、cache 与基线无差异。使用 081 Domain 与 082 Parity，未改公共工程、锁文件、样本或 Python。

## 在工作树根目录复验

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Tiles.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Tiles.Tests --no-restore -c Release
dotnet test tests/Tiles.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定离线还原 4 个工程。最终两次 Release 各通过 20/20，失败 0，跳过 0。VSTest 未设 VSTEST_ARTIFACTS_DIRECTORY，沿用用户临时目录。无编译警告。

| 对照范围 | 结果 |
|---|---|
| 080 shanten 4 条 | regular_red、pairs、orphans、fifth_copy。三类及最小值或 tile_count 错误码全部一致 |
| 080 ukeire 2 条 | red_quota、called_once。精确比较 34 种已见数、实体摸牌次序、三类向听、有效牌次序和余量、余量总计。各为 5s、8s 各 4 张 |
| 冷热与并发 | 6 条各在新实例和同实例重复调用，12 次对照差异 0，非法输入重复拒绝。固定种子 1601，最多四路共享实例，200 个和牌普通向听均为 -1，逐张去牌 2800 次均为 0 |
| 016 额外金标 | 三组固定字牌，单色剩余 4 或 5 张，独立枚举一面子一对子目标，比对最大重合数，1773/1773。另测字牌不成顺、四枚上限、七对不重复计四张、国士十三面、手牌置换 |
| 017 和 031 相关边界 | 吃碰、暗杠、明杠、加杠、被鸣牌去重、非零座位、牌河和指示牌变化、无剩余摸牌、赤牌配额冲突、未知手牌、摸切与手切、立直、重复动作 ID、舍牌保持已见数。仅 031 的实体摸牌候选属于本卡 |

首次测试 17/18。新增四副露用例自拟期望 33 种，实际 30 种。用 python -B 调用原 src.mahjong.shanten.calculate 对碰 1z 至 4z、手持 1z 逐一加牌复算。1z 已用完，2z 至 4z 各仅剩一张，均无法凑对。原实现同样只接受全部数牌和 5z 至 7z。已改自拟断言为逐项比较 30 种各 4 张，未改 080 期望或生产算法。另加上表穷举和并发两项。无未解释差异。

## 下游约定

- MahjongCodex.Tiles.TileMath 实现 ITileMath。Calculate(hand, meldCount) 接受等效 13 或 14 张，赤五按 Tile.Base 合并。只传组数无法排除副露已占用的同牌。例如碰 1z 至 4z、手持 1z，组数入口返回 0，完整快照返回 1。087、088 有副露时请用 Calculate(State) 或 Ukeire(State).Shanten（仅等效 13 张）。若只注入 ITileMath 且需要等效 14 张完整副露计算，建议子总控增补 Shanten Calculate(State state)；本卡未修改共享端口。
- 副露含暗杠时七对和国士不可用。081 两字段为 int，取 TileMath.Unavailable（int.MaxValue），保证 Minimum 只取普通形。对照时将该值投影回 Python null。普通形按花色与字牌分组，求合法目标最少缺张再减一。每实例最多 8192 项，按插入顺序淘汰，键包含组长度、手牌与自家固定牌计数。与 Python LRU 淘汰顺序不同，未测命中率和性能。仅缓存不可变的计算结果，不持有快照或会话。
- Ukeire 返回降低最低向听的基础牌和正余量，余量为未见张数上界。静态 VisibleCounts(State) 返回 34 种基础牌计数，Draws(State, reds) 保留赤牌身份，配额按万筒索，可省略。ForDiscards(State, legalActions) 由调用者提供合法动作，按 ID 查询舍牌和立直结果，动作顺序以输入为准。后台版本化预计算涉及规则和防守，留给 088。
- 只用合成数据。未跑全局测试、下游规则或搜索、端到端和性能验收。未接触实机、真实日志、网络、账号、额度、推理或发布。
