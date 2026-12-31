# 第 23 批 · 完整离线对局和赛后复盘

本批首轮派单已结束。验收见[本地候选报告](../reports/batch23/README.md)。下文记录启动时的工作范围，不自动续派。

用户授权启动。仅六条二级路线的本批合成工作可派单。各子总控自主定卡，第一波各安排一名三级，独立工作树，首卡用下列编号，先做最小可交付闭环。按管理手册建委托，先提交再 assign，提交后 open，再创建三级。所有三级在本路线 scratch/l3.json 登记代号供一级绑定。使用管理脚本只会建树，不会自动创建会话。不得自行改主树、其他路线、公共工程或本契约。仅本地提交，不推送发布。实机单列由一级协调，所有本批路线禁止采集游戏、真实日志、真实推理和账号访问。

## 跨线接口（C#，public，参数顺序及命名空间固定）

- integration-game 600 在 dotnet/src/WebStream/ 增加 MahjongCodex.WebStream.FrozenRows，静态 IEnumerable<WebRow> Read(string directory, string matchId, IClock clock, CancellationToken token)。directory 是 demo-v1 目录。仅允许清单中的 demo-01 至 demo-20，按已核实 SHA 校验单文件，禁止链接及真实源。按需逐个把 events 转换为和 App/UI/ReplayIndex.cs 一致的 WebRow，Seq 从1，Seen=clock.Now。不要传 annotations。覆盖20场序号、取消、损坏及隔离。
- csharp 229 在 dotnet/src/App/Runtime/Composition/ 增加 MahjongCodex.App.Runtime.Composition.MatchCursor，构造 (IEnumerable<WebRow> rows, string matchId, string format, IClock clock)，IDisposable，public bool Next(out long seq)，public int EventCount { get; }。每次拉取直到下一有效决策并返回其序号，严格按 ReplayIndex 的 Tracker 和 IsCurrent 口径，校验连续、重复、截断和 end_game，无下一决策且完整结束才返回 false。无 UI，无文件读写。用已有20场合成事件对照 DemoLibrary。前两条的 WebRow/IClock 均在 MahjongCodex.Domain。
- features 400 在 dotnet/src/Replay/ 增加 MahjongCodex.Replay.MatchJournal，静态 void Save(string root, string matchId, string format, int eventCount, IReadOnlyList<long> sequences, IReadOnlyList<int> scores) 与静态 string? Load(string root, Func<string,string,int,IReadOnlyList<long>,IReadOnlyList<int>,bool> validate)。root 为程序可写根，存到独立子目录。记录完成场次和有序决策引用、终局积分，保留历史并能取最近一场。Load 返回经回调核对通过的最近 matchId，无记录返回 null。记录仅引用不可变 SHA 冻结库，实际动作与模拟建议从原巡复现。拒绝越界或链接、坏数据，原子保存，勿覆盖228配置。
- desktop 500 在 dotnet/src/App/IntegratedDemo/ 改 DemoController、PlaybackBar 等，保留现有入口和 V3.1。新增整场开始、暂停继续、停止、赛后进入复盘、最近对局重开。用 dotnet/src/App/Batch23/MatchBridge.cs（只读）Start(Player.Match) 获取 IMatchRun，逐个 Tick 调用 Next，返回的 hand/turn 都从0开始，跨局推进。false 表示完整结束，Saved 决定保存提示。LastCompleted(matches) 返回要打开的场次 ID。过程中禁止显示未来记录、当前实际选择、局末信息、未到巡的结算。异常/取消撤销旧建议。保持原演示模式可用。测试可注入模拟接口。真实装配由一级在合入候选完成。委托 ui=true，reviews 包含 visual。在 scratch 提供开发 SHA 和候选位置给视觉，未有证据停 REVIEW。
- qa 700 在 qa/ 或 tests/TASK-700/ 写独立离线验收工具，指定候选目录，检查20场事件、逐巡、积分、保存重开以及异常，调用集成后 MatchBridge（一级公开 static void Configure(string root)，root 为含 demo-v1 的目录，命名空间 MahjongCodex.App.Batch23，类 MatchComposition），或元数据反射。不要修改生产项目。未有集成候选先自测工具和基线。
- visual 300 在 visual/ 或 tests/TASK-300/ 做对照和视觉复验准备，只验明确的本项目离线窗口，按 docs/05-workflow.md 对比原型。检查 desktop 的 dev/task-500 完整SHA，正式视觉记录写入本路线 management/reviews/visual/TASK-500/。无可用候选就明确待验，不能假通过。

一级负责 App/Batch23/ 的装配与 App.xaml.cs 的入口、跨路线候选和包。所有路线只验合成环境，不自动发布。需要其他线时使用契约和独立夹具，不复制未审开发成果。每条完成后按 management/README.md 复核和合入自己的集成树即可，保留工作树。全局待验需如实标明。

本机从各树点加载 D:/MahjongCodex/scratch/activate.ps1，离线 Feed 为 D:/MahjongCodex/scratch/feed。20 场合成数据可从 D:/MahjongCodex/scratch/demo-v1 只读或复制到本树 scratch，不读取其他实际日志。使用 --locked-mode 和 -p:NuGetAudit=false。勿执行全局测试。禁止串用别的会话正在写的 obj、bin。
