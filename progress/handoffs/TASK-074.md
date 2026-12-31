# TASK-074 交接

- REVIEW，dev/task-074，webstate，基线 5eb5d24。实现 src.web.state.Tracker，按序返回 Replay 前缀及可靠普通舍牌窗口的 Snapshot、Result。仅改本卡、src/web/state/__init__.py、tests/TASK-074/test_state.py、报告与本交接。无公共依赖变更。
- 在 .worktrees/webstate 首先运行 git status -sb，再运行 python -m unittest discover -s tests/TASK-074 -v。Windows AMD64、Python 3.13.3 下 11 项合成测试通过。[报告](../../reports/TASK-074/README.md) 含验证边界。未接真实客户端或模型。
- 077/078 须把 start_game 也传给新 Tracker，仅传 mjai_event。每个非空 prefix 都推进 072。无 snapshot 时撤销旧窗口，失同步 ValueError 后丢弃实例，等可信开局。流末 end_game 返回三项 None。
- 接口缺口包括外层 seq 混排响应、缺少按钮及房规证据。请由 076 校验含响应的连续行，不能直接比较 prefix.source_seq 与外层 seq。特殊反应、立直锁定和不确定窗口只给前缀。若需开放这些窗口，需总控补充可信动作与规则来源。暂不支持缺结果直接换局、未确认立直继续摸牌等变体。
- 无本卡阻塞。总控复测后按工作流合入，078 再验证五路合成装配。没有同批分支依赖，无需刷新共享文件。
