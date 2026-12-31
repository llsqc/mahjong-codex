# TASK-060 交接

- REVIEW，dev/task-060，基线 212af43，工作树 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\strategy。
- Scheduler 和 Offline 接受可选 goal 与 match_rules，按当前完整合法集调用 055，只合入 v1_facts()。本地解释见 ticket.strategy。无目标不推断，未改动作权限、核验器、请求结构或缓存内容。
- 文件为 src/decision/ 下根、offline、endgame 三个 __init__.py，tests/TASK-060/test_strategy.py、reports/TASK-060/README.md、本卡和本交接。无其他待提交文件或共享依赖请求。
- Windows CPython 3.13.3，复现命令和首轮断言修正见 reports/TASK-060/README.md。060 六项与 023、042、045、055、056 共 63 项回归均通过。
- 无阻塞。仅合成牌局与模拟客户端，未验证真实服务或延迟，未进行视觉、捕获或游戏测试。比较限 055 单家情形。
- 下次在上述目录先运行 git status -sb。总控验收时复核调度器与离线入口差异，调用方需显式提供同轮规则、目标和适用的计分事件。保留原核验白名单，不将策略直接用于展示。
