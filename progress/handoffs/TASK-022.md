# TASK-022 交接

- REVIEW，dev/task-022，.worktrees/client，基线 6efe53f。无阻塞。
- src/codex_client/client.py 复用 003 的 stdio 基础和隔离启动配置，沿用 009 的模型与账号校验。进程预热，每次决策单独临时线程。007 Request 对照 018 Result 后发送。分段计时、单调截止、取消、重复保护及失败后下轮恢复均已实现。
- 修改仅上述新文件、tests/TASK-022/{peer.py,test_client.py}、reports/TASK-022/README.md、本卡和本交接。无共享接口修改请求、无其他待提交依赖。scratch 下离线协议不合并。
- Windows 11，Python 3.13.3。本机 codex.exe 0.180.0-alpha.5.1 仅核对帮助和生成协议。python -B -m unittest discover -s tests/TASK-022 -v 模拟 15 项通过。003、007、009、018 离线回归 49 项通过，009 真实 Akagi 项缺构建产物跳过。[报告和接入说明](../../reports/TASK-022/README.md)。
- 本批未测试真实账号、推理、断网、Steam 或性能。009 额度安排已用完，勿追加实发。模拟计时只用于检查采集逻辑。
- 下次从 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\client 先运行 git status -sb。总控离线复核再合并。023 请传同快照完整枚举、绝对单调秒截止和取消信号，负责展示前的终态判断，024 负责理由语义。未合并或推送。
