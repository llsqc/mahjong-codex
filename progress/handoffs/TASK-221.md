# TASK-221 交接

- REVIEW，dev/task-221，cs-warm，基线 9d00087e59a68d8177ca1316491c0427acd8d2b6。
- DecisionClient.cs 增加显式 WarmupAsync，复用互斥、绝对截止、访问检查与清理路径。保留逐巡隔离和编号账本。预热零 turn，故障不重发。具体类供装配层调用，未改共享接口或真实启动策略。
- 修改范围为上述文件、dotnet/tests/Codex.Tests/Task221/ 两个测试文件、报告、本卡和交接。无待提交产物或前置阻塞。
- Windows x64 SDK 10.0.405，按[报告](../../reports/TASK-221/README.md)离线锁定还原，Release 定向 29/29。内存模拟加 220 受控子进程。3500 ms 模拟窗口仍超时。传输空闲退出在下次 I/O 识别，DisposeAsync 可等待清理。
- 未接宿主或实机，未读真实日志，未启动真实服务或查询账号额度，未测视觉、游戏、真实推理或多级进程。旧暂停项保持原状。
- 子总控在 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-warm 先运行 git status -sb，核对本卡提交，按报告还原并运行 dotnet test dotnet/tests/Codex.Tests -c Release --no-restore --filter FullyQualifiedName~Task221。合并时保留 220 的 PeerFixture 和 086 模拟夹具，按桌独占客户端，换源销毁。
