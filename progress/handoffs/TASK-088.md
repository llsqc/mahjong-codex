# TASK-088 交接

- REVIEW，dev/task-088，cs-search，基线 2514c57。交付提交用 git log -1 --oneline -- progress/handoffs/TASK-088.md 定位。
- 已交付 ISearch、两巡搜索、分家防守与风险、单人和牌顺位、版本化后台搜索和摸牌预计算。修改仅 dotnet/src/Strategy 下新增 7 个 C# 文件、dotnet/tests/Strategy.Tests/SearchTests.cs、tests/TASK-088 合成对照、报告、本卡与交接，无另留待提交文件。
- 见[报告和复验命令](../../reports/TASK-088/README.md)。SDK 10.0.405，离线锁定还原，仅 Strategy.Tests Release 两轮各 16/16。7 组固定预算、198 条事实、247 个分支、497 个后续选择、48 次顺位投影精确一致。另用 080 两组摸牌样本和模拟 IRules。
- 无本卡阻塞。091 注意 Rank 仅排序舍牌和立直，其他动作保留原位。取消抛出，过期或预算不完整返回空。Score 缺 basic、pot，由结算调用方补入。DrawCache 以版本绑定外层规则上下文，消费前重验。固定组计算开销待 097 评估。未改共享接口或项目文件。
- 未验真实规则组装、端到端性能、实机、真实日志、网络、账号、额度、推理、全局测试和发布。首次夹具相对路径错误已修复。
- 恢复目录 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-search，先 git status -sb。请迁移子总控按报告复验后合入，开发树停止写入。

## C# 路线验收 DONE
审核 b8a3c149，开发树与集成树分别复验。Strategy Release 16/16，仅限任务卡范围。 仅离线，无实机或云端验证。
