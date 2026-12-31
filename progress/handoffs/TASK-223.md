# TASK-223 交接

- REVIEW，dev/task-223，cs-lifecycle，基线 cc34c9d0f320630de6f4d8880d500a39ee017669。
- SyntheticSession 实现 218，OfflineHost 与 Flow 接 219 受保护 Tail、221 可选模拟预热和 224 绝对预算。切桌先撤销和释放旧代。身份失效须重选，内容失步等可信开局。
- 提交范围为上述三处生产代码、Task223/LifecycleTests.cs、本卡、报告及交接。无工程改动或待协调阻塞。保留旧路径入口。225 从 ISessionDisplay 接收未确认状态，227 负责组合根与可控进程最终回收。
- Windows x64，SDK 10.0.405。仅按[报告](../../reports/TASK-223/README.md)本地锁定还原与定向 Release 复验，最终两轮各 17/17。仅合成与内存模拟。未验真实链路、子进程、界面或全局测试，不恢复暂停项。
- 下次进入 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-lifecycle，先 git status -sb。迁移子总控核对本地提交及报告，再按原命令限卡复验。225/227 可按报告示例装配。未合并、推送或发布。
