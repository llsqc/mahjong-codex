# TASK-058 交接

- REVIEW，dev/task-058，.worktrees/lookahead，基线 85a4683。
- 新增 src/mahjong/lookahead/__init__.py 的 search，比较合法候选首摸与再舍后的第二摸有效余量。默认禁用，显式同步调用，按候选原子返回，支持截止、取消和查询上限。
- 新增 tests/TASK-058/test_search.py、benchmark.py、reports/TASK-058/README.md、本交接，更新任务卡。无共享接口修改请求，无计划外待提交文件。
- Windows AMD64 Python 3.13.3，合成离线 7 项通过。复现命令、对照修正、冷暖耗时及假设见 [报告](../../reports/TASK-058/README.md)。未见仅为上界，未知赤配额共享余量。
- 无阻塞。未做真实、视觉、云端及调度集成。037 后台调用时按快照版本失效，检查 complete，接入打点和合法性，不在主决策线程启用全量搜索。
- 下次打开 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\lookahead 先运行 git status -sb。总控复核本卡测试、报告与提交范围后验收，统一维护索引。
