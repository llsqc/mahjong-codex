# TASK-201 V3.1 主面板与对局助手

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-200
工作树 cs-panel

## 归属及技术选型
第十九批，integration/csharp，C# 迁移子总控验收，仅本线 DONE。Windows x64、.NET 10 WPF/MVVM，C# 与 XAML，生产桌面和 xUnit 测试。沿用 094、096，100–104 仅参考。无新包或 Python 运行时。

## 定稿和目标
固定设计提交 3980c50b37aab23753a620f7fcb9529603041725。逐一用 git show 3980c50b37aab23753a620f7fcb9529603041725:路径 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。以 17 为准，HTML 仅作展示参考，禁止运行或随包分发。先读 reports/TASK-200/README.md，使用已冻结接口。
实现三页导航、响应式主窗、状态与目标确认、手牌摸牌、首选与合法响应、再选试打和恢复。只用 200 公共类型，通过插槽承载 203–205，试打与复盘不覆盖实时首选。测试窄宽切换、失效及未知字段。

暖白、墨绿、金色首选和蓝色候选。默认紧凑，任一对手立直、同巡有效合法分歧或合法鸣牌应答展开，应答优先于对手回合收缩。过期、失焦、失同步、切源、停止、断连立即撤销。未知值省略或明确未知，禁用演示数据填补生产输出。试打不改首选，显示不操作游戏。

## 写入范围
仅 dotnet/src/Desktop/ 下的 MainPanel/，dotnet/tests/Desktop.Tests/V31/Task201/、tests/TASK-201/、reports/TASK-201/、本卡、progress/handoffs/TASK-201.md。建议工作树 cs-panel。保留现有调用兼容。禁止改其他模块、共享工程、锁文件、看板及其他任务；接口冲突报子总控。

## 验收
从 dotnet 目录离线锁定还原，dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task201，测试类名含 Task201。仅合成数据，视图编译与无窗口逻辑测试，禁止启窗、截图、全局热键实测、真实牌局、网络、账号、推理、发布或全局测试。覆盖正常、异常、撤销及缺数据，逐项列未验、接线边界和命令。按 AGENTS.md 提交 REVIEW。

## 进度
已交付 MainPanelWindow、PanelModel 和本卡测试。离线锁定还原与 WPF Release 编译通过，合成测试 12/12。未启窗或联调宿主。见[报告](../reports/TASK-201/README.md)与[交接](../progress/handoffs/TASK-201.md)。
