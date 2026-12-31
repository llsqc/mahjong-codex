# TASK-094 交接

- REVIEW，dev/task-094，cs-shell，基线 677a114。交付提交用 git log -1 --oneline -- progress/handoffs/TASK-094.md 定位。
- dotnet/src/Desktop 内设置、两个窗口及视图模型、只读 AdvicePanel，dotnet/tests/Desktop.Tests 内 SettingsTests、ShellTests。另含正式卡、[报告及 096 接线说明](../../reports/TASK-094/README.md)和本交接。无共享接口请求、无工程或锁文件修改，无另留待提交文件。
- Windows x64、SDK 10.0.405。按报告从 dotnet 目录使用子总控只读包源锁定还原，dotnet test tests/Desktop.Tests --no-restore -c Release 两次 29/29，0 失败、0 跳过。080 合成夹具 3 条及本卡合成配置、队列、手动时钟。所检字段无未解释差异。
- 096 负责显式确认目标、传递焦点与同步状态、单源互斥、取消和释放外设。每次 Begin 返回独立展示端口。未接入实际设备或服务，WPF 仅编译。099 经授权再测穿透、焦点、跨屏及关闭。无本卡阻塞。
- 恢复 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-shell，先 git status -sb，核对提交后按报告复验。请子总控审核合入并推进 096 依赖。

## C# 路线验收 DONE
审核 353f7429，开发树与集成树分别复验。Desktop Release 29/29，仅限任务卡范围。 仅离线，无实机或云端验证。
