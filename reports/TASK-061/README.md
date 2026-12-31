# TASK-061 离线验证

Windows AMD64，Python 3.13.3，标准库与基线 212af43 的领域、麻将数学模块。仅用本地合成牌局，无服务调用。PowerShell 复现如下。

```powershell
Set-Location 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\searchpool'
$py = 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env\.venv\Scripts\python.exe'
& $py -B -m unittest discover -s tests/TASK-061 -v
& $py -B -m unittest discover -s tests/TASK-058 -v
& $py -B -m tests.TASK-061.benchmark
& $py -B scripts/manage.py check
git diff --check
git diff --cached --check
```

## 结果

061 的 7 项和 058 的 7 项均通过。基准从本地 git show 读取 212af43 的 058 源码，在内存中对照。闭门例沿用 058 的 ACTIONS 和 REDS，切 6m 等 2m/5m 共 8 张，切 3m 等 5m 共 4 张。闭门、一向听未知赤配额、立直、短局四例的完整嵌套字段与查询数逐一相等。058 四碰例独立穷举赤五与普通五两种舍牌、未见实体首摸及后续每种舍牌的有效实体多重集，覆盖碰后第四张无法成对的情形。另按种子 61 对照 016 的 250 手牌及七对、国士固定例，全部一致。

每组计时前清空 016 花色表，冷为首次，暖为随后十次。闭门例同步两组均完成 2/2，30699 次查询。后台从 submit 入口计到工作线程发布，含排队，不含调用方轮询间隔和线程创建。单位 ms。

| 路径 | 冷 | 暖中位 | 暖范围 | 完整缓存命中 |
|---|---:|---:|---:|---|
| 058 同步 | 763.820 | 548.146 | 544.471–552.872 | 无 |
| 061 同步 | 307.072 | 90.533 | 89.151–93.012 | 无 |
| 061 后台 | 310.013 | 0.050 | 未采集 | 冷 0/1，暖 10/10，均完成 2/2 |

| 限制 | 实测 ms | 超限 ms | 完成 | 状态 |
|---|---:|---:|---:|---|
| 058 同步暖 10 ms | 10.060 | 0.060 | 0/2 | timeout，292 次 |
| 061 同步暖 10 ms | 10.158 | 0.158 | 0/2 | timeout，1794 次 |
| 后台冷 10 ms | 10.044 | 0.044 | 0/2 | timeout |
| 后台命中 10 ms | 0.090 | 0 | 2/2 | complete |
| 后台换局花色表暖 10 ms | 10.096 | 0.096 | 0/2 | timeout |
| 后台零时间 | 0 | 0 | 0/2 | budget，直接返回，记录工作时间为零 |

限时各为单次测量。模拟时钟另测 10 ms，零查询预算也直接终止。单次向听、线程调度、GIL 及内存释放会影响延迟，协作截止不保证硬实时。10 ms 未命中样例无可用候选，不能推算实战达标率。

## 接入与边界

- 058 的 search 保持同步，新增可选 on_progress。首查用 016 校验，后续按两组花色分别合并 016 的 _suit 表，再按面子数与雀头互补取最小值。整手与半手缓存每次搜索分别至多 32768、4096 项。沿用 016 私有 _INDEX、_ORPHANS、_suit，变更时重跑对照。每次逻辑查询含命中均计入预算。
- 037 可持有 src.mahjong.search.SearchPool(capacity=4)，调用 submit(version, match_id, hand_id, state, actions, time_ms=10, max_probes=100000, reds=(1,1,1))。赤配额仅为样例，未知用 None。传入同快照可信动作，按优先级排列。每池一个决策流，非负整数版本跨手局严格递增。单后台线程，至多一个待处理任务，新版取消旧版。poll(version) 不等待搜索，过期或已关闭返回 None。调用方仍须在使用前核对最新版本及自身截止。
- Update.result.projections 仅含已完整计算的舍牌、立直候选，按输入顺序。running、budget、timeout、cancelled、invalid、unavailable 都不可作完整排名。complete 只表示给定的适用候选全部算完，不保证合法集合完备。测试用线程门闩核对首项发布、非主线程、取消、待处理替换、旧任务强行晚返与关闭释放。cancel(version) 仅取消活动请求。退出时 close() 等待工作线程退出并清缓存，可用上下文管理。
- 完整结果 LRU 键含比赛、手局、完整 State JSON（含规则）、赤配额和完整动作 JSON 集合（含 ID），优先级重排后按新顺序返回，命中 probes=0。换局清空，容量零禁用。验证规则、赤配额、本场、候选变化及淘汰，部分结果不缓存。输入键不同采取保守未命中。
- 沿用 058 结构假设，未见数为上界。未做打点、正式调度、真实对局、视觉、捕获或云端验证。
