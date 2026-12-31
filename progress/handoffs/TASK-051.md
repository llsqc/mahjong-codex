# TASK-051 交接

- REVIEW，dev/task-051，.worktrees/portable，基线 12aeef4。
- packaging/preview/build.py 构建 Windows x64 控制台目录包，entry.py 自检本地算法并按 preview-v1 分派参数。仅发现本树 src/manual 和 src/settings 的包入口或同名 .py 文件。
- 修改限上述脚本、tests/TASK-051/test_preview.py、reports/TASK-051/、本交接及任务卡。无公共接口修改请求。dist/MahjongCodexPreview 整目录留在本树，忽略且不提交。
- Windows 11，Python 3.13.3 x64，PyInstaller 6.22.3。两次构建，8 项测试通过，真实 EXE 异目录及中文空格路径自检返回 0，缺手动入口返回 2。模拟参考与回答，异常及透传为单元测试。详见 [报告与命令](../../reports/TASK-051/README.md)。
- 无当前阻塞。未测 050/052 真实集成、净机、许可、服务、游戏及视觉。包含调度模块静态依赖，未发起网络调用。
- 下次打开 portable 先运行 git status -sb。总控合入 050、052 后在合并树使用已有环境按报告重建，复测 --self-test、--demo 和任务测试，核对新增依赖并更新清单。重建覆盖专用输出目录。029/030 另行验收。
