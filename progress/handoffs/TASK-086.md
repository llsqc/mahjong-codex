# TASK-086 交接

- REVIEW，dev/task-086，cs-client，起点 677a114，提交定位 git log -1 --oneline -- progress/handoffs/TASK-086.md。
- dotnet/src/Codex 的 CompactRequest、DecisionClient、Protocol 和 dotnet/tests/Codex.Tests 的 Simulation、ClientTests，加正式卡、报告、交接。无其他待提交文件，无公共变更请求。
- Windows SDK 10.0.405。在 dotnet 内按[报告](../../reports/TASK-086/README.md)设置本树包路径、指定只读缓存锁定还原，运行 dotnet test tests/Codex.Tests --no-restore -c Release。51/51 通过，080 合成夹具使用 6 条，所检字段无未解释差异。协议仅内存模拟，无真实预检、请求、账户额度访问、全局测试或发布。
- 091 先校验独立完整动作集、参考与活动窗口，传本地绝对截止和取消信号。093 每会话独立实例，按 CodexFailure.Kind 和 Code 处理失败。启用 MCP 直接拒绝，不启动进程。断连后仅新决策重建，换源释放。真实兼容性、端到端与性能未验，无本卡阻塞。
- 恢复 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-client，先 git status -sb。请迁移子总控核对提交、复验本卡再合入，保留模拟限制。

## C# 路线验收 DONE
审核 fc66967，开发树与集成树分别复验。Codex Release 51/51，仅限任务卡范围。 仅离线，无实机或云端验证。
