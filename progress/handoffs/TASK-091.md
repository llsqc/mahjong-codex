# TASK-091 交接

- REVIEW，dev/task-091，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-decision，起点 110db3054fbc0220a3db9f9556eeada959a628a3。本卡提交用 `git log -1 --oneline -- tasks/TASK-091.md` 定位。
- 已接 081、083、087–089，实现事实与理由核验、终局顺位、离线排序与深度单次调度。网页只收已绑定参考，传输异常按有效参考兜底，取消隔离。093 请按[报告](../../reports/TASK-091/README.md)传首次机会、086 截止函数及错误映射，先匹配再单次提交，换窗撤销。
- 变更限 dotnet/src/Decision 三个 C# 文件、dotnet/tests/Decision.Tests 三个测试文件、tests/TASK-091 合成对照脚本及数据、报告、卡及本交接。无公共接口请求，提交后无计划外文件。
- 从上述目录先运行 `git status -sb`。Windows SDK 10.0.405，报告列出离线还原与本卡 Release 复验命令。两轮各 64/64，双赛制四个窗口 260 项事实、52 个排序位置一致，决策 10、verify 4 无未解释差异。只有合成数据和模拟适配器。
- 无阻塞。未实测或全局测试，未接真实服务、日志、账号、额度和推理。未移植假设放铳和换家支付对照、策略文案、旧 CLI 和观察器。详细差异和边界见报告。
- 开发停写，交子总控复验合并。后续 093 组装 086、091、092 进行合成网页联调，096 负责活动源、清屏及最后展示核验。
