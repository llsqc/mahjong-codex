# TASK-220 交接

- REVIEW，dev/task-220，cs-pipe，基线 ea3867005bfdc09d09b9fd6a5e221606fce6a7e0。
- 完成受控启动描述、可注入标准流传输、合成子进程及客户端定向复验。启动描述默认关闭，宿主取得授权与可信进程后才能交接所有权。
- 变更为 dotnet/src/Codex/Transport/{CodexLaunch,StdioTransport}.cs、dotnet/tests/Codex.Tests/Task220/PipeTests.cs、tests/TASK-220/Peer.cs、本卡、本交接与报告。无另留文件、依赖或共享签名修改请求。
- Windows x64 SDK 10.0.405，锁定还原后 Release 两轮各 23/23。首次回显乱码已修正。详见[复现命令、差异和 221 接入说明](../../reports/TASK-220/README.md)。
- 仅合成与本地模拟。真实 CLI、账号额度、推理、实机和多级进程回收未验。暂停项保持关闭。当前无卡内阻塞。
- 下次进入 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-pipe，先运行 git status -sb。请子总控按报告复验后接收本卡，再推进 221。保留原 086 握手和防重发逻辑，宿主按需等待 DisposeAsync。
