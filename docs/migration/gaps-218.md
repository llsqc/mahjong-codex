# 第 22 批 · Python 与 C# 功能差异审计

## 基准与判定

以 integration/control 的 d9c1f49 为 Python 全量快照，integration/csharp 的 9d9eaef 为 R2。353ff5799b1d498b1d31c79acfe0e6f0cb33c0ae 已快进到迁移线，生产代码与 d9c1f49 相同。按 git ls-tree -r 盘点 src 全部 73 个文件（含 Rust、Cargo 与包入口），dotnet/src 16 个工程（含测试辅助 Parity），再核查入口、调用点、已有定向测试和报告。下表左列相对 src/，右列相对 dotnet/src/，Tests 指 dotnet/tests/ 对应工程。证据是仓库已有覆盖，本次静态审计未重跑历史测试。文件对应不证明全量行为等价。

- git diff --name-status 9d9eaef d9c1f49 -- src dotnet migration benchmarks scripts packaging 显示 C#、迁移工具和包装无差异。新增 web/discovery、web/scenarios、overlay/web、codex_client/warmup 的 __init__.py 和 benchmarks/web_stability 两文件。scripts 另有四项新增及 scopes.py 更新，见下文。main b54bc77 已有四模块，缺 R2 的 App.xaml.cs、IntegratedDemo/DemoController.cs 变更和 PortablePreferences.cs。
- 逐支 git merge-base --is-ancestor dev/task-NNN d9c1f49 对 100–125 全通过。不能把已合入的 Python、原型或报告当成 C# 已接线。对未迁入的分支用 git diff --name-only HEAD...分支 核对生产目录。011/012/013 的 vision/hand、table、hud，078 a96dfe0 的 web/integration 属暂停分支，070 仅保留既有证据。不引入这些分支或运行其入口。
- P0 阻断本批离线闭环，P1 为补充验证或独立能力，P2 留作工具或另批。部分表示已有可复用子集。待验包括范围外实机或缺专项对照。增量为现有两端均不足的生产能力。

## 逐域核查

| Python | C# 与证据 | 状态、优先级、任务及验收边界 |
|---|---|---|
| domain/core、state、decision | Domain/V1、State、Table、Moves、Decision、Ports，ContractTests、SessionTests，081 | 已实现，P0 增量 218。复用 TableSession、DecisionKey、时钟，区分演示/离线联调/禁用真实入口，禁止跨源共享状态 |
| mahjong/shanten、ukeire | Tiles/Regular、TileMath，083 和 migration/fixtures | 已实现，P1 待验 222/227。检查赤五和副露手数，保持向听与有效牌基线 |
| mahjong/actions（含 eligibility）、scoring（含 shapes、yaku）、rules/match | Scoring/Moves、History、Rules、Shapes、Yaku、Payments、Match，087 ActionTests/ScoreTests/MatchTests | 部分，P0 222。双赛制逐例核对动作集合、目标、消耗、和牌证据与结算边界，证据不足不补造 |
| mahjong/cache、defense、lookahead、rank、risk、search | Strategy/DrawCache、Defense、Lookahead、Placement、RiskModel、Search、SearchPool，088 SearchTests | 已实现，P1 待验 224/227。检查有限预算、缓存隔离和本地降级合法性，不推断实战胜率 |
| state/memory、web/state | GameState/StrategyMemory、Snapshots、Tracker、Transitions，089 StateTests/ParityTests | 部分，P0 222/223。核对特殊动作后的手牌、牌河、局号与可信开局，换桌清空记忆 |
| manual/snapshot、turns、__main__ | GameState/Snapshots.Manual，089 | 部分，P2 后续。没有对应完整逐巡手动工作流，禁止用手填补日志断序 |
| akagi/__init__、resident、codec.rs、worker.rs、main.rs、Cargo | Akagi/LocalWorker、Protocol，085 WorkerTests | 已实现未接实机，P2 待验。保留 Rust 进程，网页仅匹配本巡 bot_reaction。227 断言不启动 worker，228 不附权重 |
| codex_client/client、compact、probe | Codex/CompactRequest、Protocol、DecisionClient，086 ClientTests | 部分，P0 220。现有 ISimulatedTransport 和 RPC 校验缺可控子进程管道。测试替身独占，不运行 probe、账号、额度或实发 |
| codex_client/warmup | DecisionClient 缓存 peer、OpenThread 和 Reserve，104 仅模拟 | 未迁移主动预热，P0 221。就绪预热不发 turn，逐巡隔离，超时、退出、取消后回收，同一决策不重发 |
| decision/facts、endgame、offline、verify | Decision/Evidence、Endgame、Scheduler，091 DecisionTests/IsolationTests | 部分，P0 224。依据、合法性和来源逐项校验，缺参考禁止伪装深度建议 |
| decision/observer、pipeline、unified（含 adapters 及 CLI） | Decision/Scheduler、WebFlow/Flow、App/OfflineHost，TimerTests、HostTests | 已实现未接线，P0 223/224。已有 5s 上限、4.5s 和 1.5s 保护，核实读取到撤销同一单调预算和取消，旧 CLI 留作对照 |
| web/tail、_schema、guard | WebStream/SessionFile、Tail、Guard、Projection，084 TailTests/GuardTests | 已实现，P0 待验 219/223/226。只读普通文件，截断轮换、失步、历史隔离，等待可信开局 |
| web/discovery | WebStream/SessionFile.Open 需给定路径，102 test_discovery.py | 未迁移，P0 219。仅显式合成根，用户选定候选，二次核验路径和身份，拒绝链接、替换和越界 |
| web/match | WebMatch/Matcher、Mjai，092 MatcherTests | 已实现，P0 待验 222/226。乱序提前响应、重复摸牌、歧义和过期无误配 |
| web/flow、暂停的 web/integration | WebFlow/Flow.PollAsync、App/OfflineHost.BindLogAsync，093/096 | 已实现未接线，P0 218/223。显式启动与停止、持续消费、换代撤销，生命周期独立于演示和视觉 |
| web/scenarios | WebFlow.Tests/FlowTests 与 Replay/SyntheticMatch，100 test_scenarios.py | 部分，P0 222 对照吃碰大明杠、立直、抢杠荣和及过，226 转为连续合成日志，覆盖双赛制 |
| overlay、overlay/web | Desktop/Overlay、OverlayWindow、Presentation、App/UI/DesktopSession，101、202、206、213、217 | 部分，P0 225。演示有独立浮窗，正式流需接入主面板和撤销，分歧须同巡，同步切源、过期、失焦、断连 |
| settings | Desktop/DesktopSettings、Preferences、App/IntegratedDemo/PortablePreferences，094/204/098 | 部分，P0 218/225/228。保留便携隔离、坏配置拒绝，不能持久化自动开启真实模式 |
| replay、reviewlog、simulation（含 melds、offline、scenarios）、metrics | Replay/Simulation、OfflineReplay、SyntheticMatch、Diagnostics，090 ReplayTests，App/UI/ReplayIndex、History | 部分，P1 226/227。逐巡来源键、耗时、故障统计与脱敏复盘，旧命令行导出非本批交付 |
| capture/windows、vision/regions、暂停的 hand/table/hud | Vision/LatestFrameSource、Regions，095 SourceTests/RegionsTests | 部分，实机采集与识别未迁移验收，P2 暂停。218 仅隔离来源，禁采集和恢复旧卡 |
| 无对应完整 Python 桌面入口 | App/App.xaml.cs、Demo、DemoDelivery、DemoLibrary、DemoPlayer、IntegratedDemo、UI、Desktop/MainPanel、Comparison、Theme、History，200–217、097 HomeProbe | 增量，P0 218/225/227。OnStartup 当前按 demo-v1 进入 ShowPlayback 或 ShowAssistantAsync，保留正式 V3.1 与 20 场，旧 DemoPlayer 不作为主页证据 |

## 工具、分支资料与验证

| 只读资产 | 去向与边界 |
|---|---|
| pyproject.toml、scripts/windows-py313.lock、scripts/manage.py、scopes.py、integrate.py、run_tests.py、restore_home_rc3.py | P2 保留工具。control 新增 integrate、restore_home_rc3 并修改 scopes。治理、旧环境与恢复工具不进客户端，禁止全局测试 |
| scripts/bench（Python、Rust、PowerShell）、benchmarks/akagi_quality、endurance、offline、quality、regression、soak、web_stability | P1 保留工具。103 长时故障与句柄、107 质量、108 虚拟预算、114 质量门槛映射 224/226/227。不可运行 live，虚拟耗时不代表真实服务 |
| migration/export、fixtures、bench、Parity/Fixtures、ParityAssert | 080/082/097 保留工具。222/227 只读对照逐项差异，性能基线不替代新链路 |
| tests/TASK-100 至 109、112、114 与对应 reports | 100–104 见逐域和 103 压测。105 复杂局面给 222，106 组合故障给 226，109 配置矩阵给 218/228，112 兼容矩阵给 219，114 给 227。均为验收依据，非真实设备授权 |
| prototypes/desktop、110/111、docs/17-desktop-ui.md | 225/227/228 以 3980c50 原型和 217 交付为基准，仅目标窗口同条件复核，功能测试不替代视觉 |
| tests/TASK-115–121、scripts/check_demo_corpus.py 和 export_demo_v1.py（两脚本为 control 增量） | P1 保留工具。115 契约、116 生成、117 固定 20 场、118 主题、119 导入去重、120 注释、121 C# 桥。227/228 回归 140 局 1498 窗口。annotations 仅离线复盘，严禁进入实时请求 |
| tests/TASK-122–125 | P1 保留增量样本。荣和放铳、杠岭上、流局连庄、延长终局分别供 222/226；裸事件不等于含建议的日志，独立于 117，缺证据显示未知 |
| packaging/preview、scripts/releasecheck、migration/demo、migration/package | 旧 PyInstaller 与 209 保留工具。113 便携规范和 098-R2 为 228 基线，P0 增量。新名独立 ZIP、检查路径/许可/哈希/私有宿主和回退，旧包不可覆盖 |

## 派单边界

218 定义应用模式及窄接口。220 管道只依赖 086 传输边界，222 只依赖既有核心和只读样本，两者可与 218 并行。219 消费 218 的绑定约定，221 复用 220，223 消费 219，224 基于既有调度和 218，225 接 223 的展示事件。226 先按 222 固化的对照作日志回放。227 汇合生产装配、专项对照、故障及视觉证据，228 只打包通过验收的版本。允许模拟子进程与合成日志，真实入口默认关闭，禁止外部服务、游戏、真实日志、账号额度和真实推理。099 暂停，不能以离线证据推断实机完成。
