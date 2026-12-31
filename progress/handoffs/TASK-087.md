# TASK-087 交接

- REVIEW，dev/task-087，cs-score，起点 2514c57。交付提交用 git log -1 --oneline -- progress/handoffs/TASK-087.md 定位。
- 完成 IRules、合法动作与振听、牌形役种和支付、东风半庄推进和延长终局。改动仅 dotnet/src/Scoring 下 7 个 C# 文件、dotnet/tests/Scoring.Tests 下 4 个 C# 文件、正式卡、[复验报告](../../reports/TASK-087/README.md)和本交接。无另留待提交文件，无公共工程、锁文件或接口修改请求。
- Windows SDK 10.0.405，按报告在 dotnet 下离线锁定还原，dotnet test tests/Scoring.Tests --no-restore -c Release 两轮各 66/66。080 基线 a505fbf 的 rules/actions/score 共 14 条全字段一致，另核两条 sources 双来源碰后动作。原 015/018/019 合成边界、一次自拟期望更正和复算命令见报告。未解释差异 0。
- 089 请传完整当前局前缀，不用空前缀冒充缺失历史。明确过和和事件用 Rules.Inspect，缺事件可传 null。立直结算缺里宝时 IRules.Evaluate 返回 null，已知里宝用 Rules.Settle。单家支付含本场，供托只在 Match.Resolve 发放。
- 无本卡阻塞。未测实机、真实日志、账号、额度、网络、推理、全局测试、下游联调、性能或发布。恢复目录 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-score，先 git status -sb。请子总控按报告复验后合入并衔接 089。

## C# 路线验收 DONE
审核 b8ce3a37，开发树与集成树分别复验。Scoring Release 66/66，仅限任务卡范围。 仅离线，无实机或云端验证。
