# TASK-205 V3.1 逐巡复盘

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-200
工作树 cs-history

## 归属及技术选型
第十九批，integration/csharp，C# 迁移子总控验收，仅本线 DONE。Windows x64、.NET 10 WPF/MVVM，C# 与 XAML，生产桌面和 xUnit 测试。沿用 094、096，100–104 仅参考。无新包或 Python 运行时。

## 定稿和目标
固定设计提交 3980c50b37aab23753a620f7fcb9529603041725。逐一用 git show 3980c50b37aab23753a620f7fcb9529603041725:路径 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。以 17 为准，HTML 仅作展示参考，禁止运行或随包分发。先读 reports/TASK-200/README.md，使用已冻结接口。
按局筛选、逐巡列表、前后巡、回看当时手牌与建议、理由和实际动作，保留稳定选择键、窄屏重排、空态与缺失证据。历史与实时明确隔离，脱敏测试无身份和原始路径，切页不触发真实建议。

暖白、墨绿、金色首选和蓝色候选。默认紧凑，任一对手立直、同巡有效合法分歧或合法鸣牌应答展开，应答优先于对手回合收缩。过期、失焦、失同步、切源、停止、断连立即撤销。未知值省略或明确未知，禁用演示数据填补生产输出。试打不改首选，显示不操作游戏。

## 写入范围
仅 dotnet/src/Desktop/ 下的 History/，dotnet/tests/Desktop.Tests/V31/Task205/、tests/TASK-205/、reports/TASK-205/、本卡、progress/handoffs/TASK-205.md。建议工作树 cs-history。保留现有调用兼容。禁止改其他模块、共享工程、锁文件、看板及其他任务；接口冲突报子总控。

## 验收
从 dotnet 目录离线锁定还原，dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task205，测试类名含 Task205。仅合成数据，视图编译与无窗口逻辑测试，禁止启窗、截图、全局热键实测、真实牌局、网络、账号、推理、发布或全局测试。覆盖正常、异常、撤销及缺数据，逐项列未验、接线边界和命令。按 AGENTS.md 提交 REVIEW。

## 20 场合成牌谱的离线边界
固定依据 git show c164f2c1eeb41d75f614031858df0dfd7e80e899:docs/18-demo-records.md。090 使用 8c8abb0 已有 Replay.Simulation，完整裸 MJAI events 按序从 1 编号，(match_id, seq) 唯一关联触发事件，禁止按牌名绑定。annotations 只作复盘旁路，严禁传入 WebRow、实时建议、推理、悬浮窗、训练或真实结果。空证据不补造。118 partial 不当完整局。115–121 数据及验收归项目总控，禁止引用开发树、修改生产签名或新增依赖。
接受 206 映射完成的只读历史条目，稳定键隔离不同场、不同世代、不同巡，注释若显示须单独标注为合成演示。禁止从 UI 解析日志或发送决策。

## 开发进度
已完成只读复盘、稳定选择、窄屏重排与缺证据处理。Release 定向合成测试 10/10，未启窗。见 [报告](../reports/TASK-205/README.md) 与 [交接](../progress/handoffs/TASK-205.md)。
