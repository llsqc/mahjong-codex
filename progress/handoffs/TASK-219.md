# TASK-219 交接

- REVIEW，dev/task-219，cs-discover，基线 77cc656e2a7768decfe5ed203c104a30f1670384。
- 实现显式扫描、脱敏明选、绑定及每次重开实际句柄保护。受保护读取断线一次重置并失效，旧路径构造兼容。
- 修改 App/Runtime/Discovery、WebStream/Discovery、SessionFile.cs、Tail.cs、App.Tests/Task219、本卡、报告及交接。无待提交的配套改动。未改工程、依赖、公共契约或看板。
- Windows x64、SDK 10.0.405，合成限定测试 18/18。还原、复验命令、首次排序差异及限制见 [报告](../../reports/TASK-219/README.md)。未验实机、UI、真实服务、根 ACL、恶意并发及 223 装配。
- 下次进入 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-discover 先执行 git status -sb。子总控限定复验后协调 223 增加接收受保护 Tail 的 Flow 和宿主入口。直接沿用路径构造会丢失身份。无本卡阻塞，不自动恢复旧暂停项。
