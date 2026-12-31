# TASK-076 交接

- REVIEW，dev/task-076，.worktrees/webguard，基线 5eb5d24。
- src/web/guard/__init__.py 导出 Guard。按代次和连续序号处理失同步，只有可信 start_game 与 start_kyoku 后进入局内，使用 seen + 5 秒排他截止。历史和已见重放不补发。
- 仅另改 tests/TASK-076/test_guard.py、reports/TASK-076/README.md、tasks/TASK-076.md 与本交接，计划同一提交，无共享文件修改。
- Windows NT 10.0.26100，Python 3.13.3。运行 python -m unittest discover -s tests/TASK-076 -v，17 项合成虚拟时间测试通过。详见 [报告](../../reports/TASK-076/README.md)。未进行真实访问、推理、账号额度查询或跨卡联测。
- 078 装配时，op=reset 取消下游在途并清空匹配和状态，保留当前 Guard 实例及水位，勿随每次 reset 行调用 Guard.reset()。后者清空全部摘要和序号，限新流。apply 且不允许时仍推进事件，禁止请求或展示。077 需自行检查静默期与触发事件的截止。
- 接口缺口为跨代稳定事件标识和可靠历史边界缺失。只能拒绝已见原样重放或标记为历史的行，重新打时间戳且标 live 的回放需上游补充来源信息。满十万种摘要时停止接纳新记录。请总控在 078 复核重放标记和取消路径。
- 下次进入 .worktrees/webguard 先执行 git status -sb，再按报告复测。待总控验收合并，无本卡阻塞。
