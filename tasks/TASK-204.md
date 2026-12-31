# TASK-204 V3.1 设置、透明度与快捷键

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-200
工作树 cs-preferences

## 归属及技术选型
第十九批，integration/csharp，C# 迁移子总控验收，仅本线 DONE。Windows x64、.NET 10 WPF/MVVM，C# 与 XAML，生产桌面和 xUnit 测试。沿用 094、096，100–104 仅参考。无新包或 Python 运行时。

## 定稿和目标
固定设计提交 3980c50b37aab23753a620f7fcb9529603041725。逐一用 git show 3980c50b37aab23753a620f7fcb9529603041725:路径 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。以 17 为准，HTML 仅作展示参考，禁止运行或随包分发。先读 reports/TASK-200/README.md，使用已冻结接口。
保留 094 兼容 API，支持嵌入页、来源与赛制、策略、预算、基础布局、透明度、快捷键、恢复默认、验证、保存与仅页内预览。V/H/Esc 默认，可修改冲突检测，注入快捷键注册与释放，禁止游戏输入。测旧配置、损坏保留、取消、冲突与失效。

暖白、墨绿、金色首选和蓝色候选。默认紧凑，任一对手立直、同巡有效合法分歧或合法鸣牌应答展开，应答优先于对手回合收缩。过期、失焦、失同步、切源、停止、断连立即撤销。未知值省略或明确未知，禁用演示数据填补生产输出。试打不改首选，显示不操作游戏。

## 写入范围
仅 dotnet/src/Desktop/ 下的 Preferences/、SettingsWindow.xaml、SettingsWindow.xaml.cs、SettingsViewModel.cs、DesktopSettings.cs，dotnet/tests/Desktop.Tests/V31/Task204/、tests/TASK-204/、reports/TASK-204/、本卡、progress/handoffs/TASK-204.md。建议工作树 cs-preferences。保留现有调用兼容。禁止改其他模块、共享工程、锁文件、看板及其他任务；接口冲突报子总控。

## 验收
从 dotnet 目录离线锁定还原，dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task204，测试类名含 Task204。仅合成数据，视图编译与无窗口逻辑测试，禁止启窗、截图、全局热键实测、真实牌局、网络、账号、推理、发布或全局测试。覆盖正常、异常、撤销及缺数据，逐项列未验、接线边界和命令。按 AGENTS.md 提交 REVIEW。

## 进度
已完成嵌入设置、兼容配置和快捷键作用域。Release 仅 Task204 合成测试 20/20。接线边界及未验项见 [报告](../reports/TASK-204/README.md) 和 [交接](../progress/handoffs/TASK-204.md)。
