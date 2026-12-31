# TASK-203 V3.1 三家危险度、候选与 AI 分歧

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-200
工作树 cs-evidence

## 归属及技术选型
第十九批，integration/csharp，C# 迁移子总控验收，仅本线 DONE。Windows x64、.NET 10 WPF/MVVM，C# 与 XAML，生产桌面和 xUnit 测试。沿用 094、096，100–104 仅参考。无新包或 Python 运行时。

## 定稿和目标
固定设计提交 3980c50b37aab23753a620f7fcb9529603041725。逐一用 git show 3980c50b37aab23753a620f7fcb9529603041725:路径 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。以 17 为准，HTML 仅作展示参考，禁止运行或随包分发。先读 reports/TASK-200/README.md，使用已冻结接口。
实现可复用比较视图。上对下三席分别展示文字风险、立直及牌河证据，全部候选展开、向听、进张明细、打点范围和顺位目标。合法同巡双方动作及理由，比较赤牌、参数和消耗牌，拒绝迟到、缺失或跨巡；试打只改局部选择。

暖白、墨绿、金色首选和蓝色候选。默认紧凑，任一对手立直、同巡有效合法分歧或合法鸣牌应答展开，应答优先于对手回合收缩。过期、失焦、失同步、切源、停止、断连立即撤销。未知值省略或明确未知，禁用演示数据填补生产输出。试打不改首选，显示不操作游戏。

## 写入范围
仅 dotnet/src/Desktop/ 下的 Comparison/，dotnet/tests/Desktop.Tests/V31/Task203/、tests/TASK-203/、reports/TASK-203/、本卡、progress/handoffs/TASK-203.md。建议工作树 cs-evidence。保留现有调用兼容。禁止改其他模块、共享工程、锁文件、看板及其他任务；接口冲突报子总控。

## 验收
从 dotnet 目录离线锁定还原，dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task203，测试类名含 Task203。仅合成数据，视图编译与无窗口逻辑测试，禁止启窗、截图、全局热键实测、真实牌局、网络、账号、推理、发布或全局测试。覆盖正常、异常、撤销及缺数据，逐项列未验、接线边界和命令。按 AGENTS.md 提交 REVIEW。

## 进度
已实现 ComparisonView 与无窗口模型，离线 Release 仅 Task203 合成测试 15/15 通过。未启窗或实机验证。见[报告](../reports/TASK-203/README.md)和[交接](../progress/handoffs/TASK-203.md)，待迁移子总控复验。
