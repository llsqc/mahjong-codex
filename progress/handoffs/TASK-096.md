# TASK-096 交接

- REVIEW，dev/task-096，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-host，起点 50ac0aa。提交用 git log -1 --oneline -- tasks/TASK-096.md 定位。
- dotnet/src/App 下 App.xaml.cs、OfflineHost.cs，dotnet/tests/App.Tests 下 HostTests.cs、Transport.cs，另含本卡、报告及交接。无公共接口请求、工程或锁文件变更，无其他待提交项。
- 079 占位已替换，WPF 入口两路均关闭。无窗口宿主组装 085 上下文、089 状态、090 回放、093 流及 094 展示、095 失效边界，注入假 worker、假句柄和内存传输。切源撤销、同编号迟到、失效清屏、失败暂停与退出已测。
- SDK 10.0.405，进入 dotnet 按[报告](../../reports/TASK-096/README.md)锁定离线还原后 dotnet test tests/App.Tests --no-restore -c Release，最终两次各 17/17，东风和半庄独立回放共 42 机会。开发中夹具与取消等待修正见报告。仅编译 WPF，无真实环境、网络、推理、账号额度、全局测试或发布。
- 无本卡阻塞。请子总控在 cs-host 先 git status -sb，再按报告复验审核合并。097 可用 OfflineHost 和 ReplayAsync，098 入口 App.csproj，无自动启用或配置持久化。真实识别、窗口、性能和候选包均未验，保持关闭，等待另行授权。

## C# 路线验收 DONE
审核 5beaa4c6，开发树与集成树分别复验。App Release 17/17，仅限任务卡范围。 仅离线，无实机或云端验证。
