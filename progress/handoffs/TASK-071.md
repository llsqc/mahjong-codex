# TASK-071 交接

- REVIEW，dev/task-071，.worktrees/residentcli，基线 e280b02。
- src/manual/__init__.py 和 turns.py 新增 --turn-session。显式传可信 worker 后首次有效输入启动 066，reset 关闭并按需重建，退出释放。独立重放完整前缀，旧版请手动走单次入口。未修改共享接口。
- 另含 tests/TASK-071/test_session.py、native.py、报告、本交接与任务卡。无其他待提交文件。
- Windows 11 AMD64，Python 3.13.3。050、057、063、071 编号回归共 29 项通过。显式真实 CPU 入口 1 项通过，双赛制连续 10 轮复用，重置、超时恢复、退出回收通过。命令及耗时见 [报告](../../reports/TASK-071/README.md)。
- 旧程序仅模拟不兼容响应。维持 063 历史范围。未测视觉、捕获、游戏、云端或打包，不分发 worker。
- 下次在 residentcli 根目录先执行 git status -sb。请总控复核 CLI 分派与帮助文本，合并后统一重建 EXE。无已知阻塞。
