# TASK-008 交接

- REVIEW，dev/task-008，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\replay，基线 101a1b8。
- src/replay/__init__.py 提供 Replay.reset、append、play 和不可变 Prefix、Marker。先筛选视角，再生成局初 State 和经 event_prefix 校验的 Event。局界和非动作信息单独记录。按每次 start_kyoku 分配局实例，截断不预读。
- 修改范围仅上述实现、tests/TASK-008/test_replay.py、reports/TASK-008/README.md、本交接和 tasks/TASK-008.md。均纳入本地提交，无共享文件修改或依赖请求。
- Windows 10.0.26100，Python 3.13.3 x64。python -m unittest discover -s tests/TASK-008 -v 共 7 项合成测试通过。管理和差异检查见报告复现命令。
- 未用真实牌谱或客户端，未做外部联调。需要授权脱敏样本后再验证方言兼容。无本卡阻塞。
- 下次在上述工作树先执行 git status -sb，复跑报告命令。请总控检查局界和立直映射后验收。合并时保留 src.domain 依赖，后续状态推演需消费 opening、events 和 markers，不能把 opening 当作当前状态。
