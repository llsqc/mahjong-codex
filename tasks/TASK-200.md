# TASK-200 V3.1 主题、麻将牌组件与展示数据契约

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-096
工作树 cs-theme

## 归属及技术选型
第十九批，integration/csharp，C# 迁移子总控验收，仅本线 DONE。Windows x64、.NET 10 WPF/MVVM，C# 与 XAML，生产桌面和 xUnit 测试。沿用 094、096，100–104 仅参考。无新包或 Python 运行时。

## 定稿和目标
固定设计提交 3980c50b37aab23753a620f7fcb9529603041725。逐一用 git show 3980c50b37aab23753a620f7fcb9529603041725:路径 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。以 17 为准，HTML 仅作展示参考，禁止运行或随包分发。读 TASK-201 至 206 划分和 085、088–096 报告。
制定共享资源字典和可访问 WPF 牌面组件（万筒索字、赤五、未知、首选与候选），提供单一不可变展示快照及来源、键、有效期、局况、合法动作、证据、风险、候选、选择、设置、复盘等可空字段。明确同巡合法分歧比较与撤销语义、各视图插槽、控制命令及组件名称。测试模型与字典内容，不创建窗口。报告给出 201–206 可直接使用的签名、XAML 引用和缺口表。

暖白、墨绿、金色首选和蓝色候选。默认紧凑，任一对手立直、同巡有效合法分歧或合法鸣牌应答展开，应答优先于对手回合收缩。过期、失焦、失同步、切源、停止、断连立即撤销。未知值省略或明确未知，禁用演示数据填补生产输出。试打不改首选，显示不操作游戏。

## 写入范围
仅 dotnet/src/Desktop/ 下的 Theme/、Presentation/，dotnet/tests/Desktop.Tests/V31/Task200/、tests/TASK-200/、reports/TASK-200/、本卡、progress/handoffs/TASK-200.md。建议工作树 cs-theme。保留现有调用兼容。禁止改其他模块、共享工程、锁文件、看板及其他任务；接口冲突报子总控。

## 验收
从 dotnet 目录离线锁定还原，dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task200，测试类名含 Task200。仅合成数据，视图编译与无窗口逻辑测试，禁止启窗、截图、全局热键实测、真实牌局、网络、账号、推理、发布或全局测试。覆盖正常、异常、撤销及缺数据，逐项列未验、接线边界和命令。按 AGENTS.md 提交 REVIEW。

## 进度
完成主题、牌面、展示快照及插槽，定向验证 12/12 通过。冻结接口与 206 组装缺口见 [报告](../reports/TASK-200/README.md) 和 [交接](../progress/handoffs/TASK-200.md)。等待子总控复验。
