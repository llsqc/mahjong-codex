# TASK-081 交接

- REVIEW，dev/task-081，cs-domain，起点 53619f0。交付提交可用 git log -1 --oneline -- progress/handoffs/TASK-081.md 定位。
- dotnet/src/Domain 下 V1、State、Moves、Decision、Table、Ports 六份 C# 源码，dotnet/tests/Domain.Tests 下 ContractTests、SessionTests。另含本卡、[报告与下游接口表](../../reports/TASK-081/README.md)及交接。无公共工程、锁文件或依赖修改请求，无另留待提交文件。
- SDK 10.0.405，按报告在 dotnet 目录锁定离线还原本卡，再 dotnet test tests/Domain.Tests --no-restore -c Release。50/50，失败 0、跳过 0。080 清单 12 组 53 条完整性通过，领域 3 例和 contracts/example.json 符合预期，相关模块只检验报告所列领域形状。未发现所检基线差异。
- 外发只用 Request，独立 Answer、Reference 对三段决策编号提前检查。本地 TableSession 和 DecisionKey 隔离换源同编号，使用活动快照验回包。历史、取消、过期、不同步、非完整动作集不启用。单源切换、时限调度和真实适配由后续卡实现。
- 仅合成与模拟。无阻塞。未测实机、真实日志、视觉、云端、worker、性能或发布。VSTest 沿用 079 临时目录回退提示。
- 恢复目录 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-domain。先 git status -sb，核对分支与提交，再按报告复验。请迁移子总控审核接口和兼容边界，验收后合入并推进 082。

## C# 路线验收 DONE
审核 0afa53a，开发树与集成树分别复验。Domain Release 50/50，v1 协议、会话代号和过期隔离通过。 仅离线，无实机或云端验证。
