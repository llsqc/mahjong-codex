# TASK-056 交接

- REVIEW，dev/task-056，基线 85a4683。目录为 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\special，打开后先运行 git status -sb。
- src/decision/facts.py 生成同动作精确事实。src/decision/verify/__init__.py 只重算目标动作并保留窗口候选作为对照，过滤错误引用。立直与默听要求牌码、摸切标志一致且为零向听。沿用原 v1、缓存与外部函数签名。
- 其余文件为 tests/TASK-056/test_special.py、reports/TASK-056/README.md、本卡及本交接，均纳入本地提交。无需公共接口变更。
- Windows，Python 3.13.3。按[报告](../../reports/TASK-056/README.md)运行编号测试。056 通过 8 项，024、042、045、047、053 合计 52 项通过。真实本地收集核验与调度，模拟服务及和牌资格，未做云端、游戏和视觉验证。
- 无离线阻塞。下一步由总控复核同一合法窗口的前提及报告。独立于 055，合并时注意 facts.py 和 verify 的并行修改，保留原基线回归与目标动作重算逻辑。
