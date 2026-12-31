# TASK-206 V3.1 数据接线与整体离线验收

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-201 TASK-202 TASK-203 TASK-204 TASK-205
工作树 cs-ui

## 归属及技术选型
第十九批，integration/csharp，C# 迁移子总控验收，仅本线 DONE。Windows x64、.NET 10 WPF/MVVM，C# 与 XAML，生产桌面和 xUnit 测试。沿用 094、096，100–104 仅参考。无新包或 Python 运行时。

## 定稿和目标
固定设计提交 3980c50b37aab23753a620f7fcb9529603041725。逐一用 git show 3980c50b37aab23753a620f7fcb9529603041725:路径 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。以 17 为准，HTML 仅作展示参考，禁止运行或随包分发。先读 reports/TASK-200/README.md，使用已冻结接口。
组装 200–205 到正式 WPF 入口，接入 096 生命周期、089 状态、088 候选风险、091 已核验建议和 090 复盘。宿主负责取证和撤销，UI 不推理。测试双来源、双赛制、布局优先级、设置持久化、试打隔离、逐巡回看、旧回调、空值与清屏；保留真实入口禁用。缺失的上游证据逐项报告，不得假造。产出 097/098 验收映射。

暖白、墨绿、金色首选和蓝色候选。默认紧凑，任一对手立直、同巡有效合法分歧或合法鸣牌应答展开，应答优先于对手回合收缩。过期、失焦、失同步、切源、停止、断连立即撤销。未知值省略或明确未知，禁用演示数据填补生产输出。试打不改首选，显示不操作游戏。

## 写入范围
仅 dotnet/src/App/ 下的 UI/、App.xaml、App.xaml.cs、OfflineHost.cs，dotnet/tests/App.Tests/V31/Task206/、tests/TASK-206/、reports/TASK-206/、本卡、progress/handoffs/TASK-206.md。建议工作树 cs-ui。保留现有调用兼容。禁止改其他模块、共享工程、锁文件、看板及其他任务；接口冲突报子总控。

## 验收
从 dotnet 目录离线锁定还原，dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task206，测试类名含 Task206。仅合成数据，视图编译与无窗口逻辑测试，禁止启窗、截图、全局热键实测、真实牌局、网络、账号、推理、发布或全局测试。覆盖正常、异常、撤销及缺数据，逐项列未验、接线边界和命令。按 AGENTS.md 提交 REVIEW。

## 20 场合成牌谱的离线边界
固定依据 git show c164f2c1eeb41d75f614031858df0dfd7e80e899:docs/18-demo-records.md。090 使用 8c8abb0 已有 Replay.Simulation，完整裸 MJAI events 按序从 1 编号，(match_id, seq) 唯一关联触发事件，禁止按牌名绑定。annotations 只作复盘旁路，严禁传入 WebRow、实时建议、推理、悬浮窗、训练或真实结果。空证据不补造。118 partial 不当完整局。115–121 数据及验收归项目总控，禁止引用开发树、修改生产签名或新增依赖。
由 App 离线适配器按 090 构造 WebRow(RowKind.MjaiEvent,1,seq,clock.Now,true,JsonSerializer.SerializeToElement(new {kind="mjai_event", @event=e}))，每场独立 AkagiLog 模拟会话与模拟时钟，送 Simulation.ReadAsync。维护来源键到 HistoryKey 的一一映射，不把内部巡号当来源序号。只在测试内用合成片段验证，不在生产注册来源。

## 开发进度
已接 WPF 入口、096 当前端口和撤销、088 证据、091 已核验类型、090 合成回放与 205 稳定键。真实入口关闭。离线锁定还原与 Release Task206 定向测试 20/20 通过。缺失证据、未验项及 097/098 映射见[报告](../reports/TASK-206/README.md)和[交接](../progress/handoffs/TASK-206.md)。
