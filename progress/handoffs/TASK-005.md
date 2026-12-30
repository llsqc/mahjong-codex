# TASK-005 交接

- BLOCKED，dev/task-005，工作树 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\capture，基线 ad0fece。
- src/capture/ 提供 Frame v1、Sample、ReplaySource、显式 HWND 选择、Windows Graphics Capture 和脱敏命令行探针。最小化、遮挡可恢复，身份变化或丢失要求重选。网页必须传客户区选区。
- 修改限 src/capture/、tests/TASK-005/、reports/TASK-005/、任务卡及本交接。scratch/ 依赖未跟踪。请总控评估 NumPy 2.3.2、windows-capture 2.0.1 和 opencv-python 5.1.0.95 的统一锁定及分发许可，TASK-007 对齐 Frame 和可选 reason。未改公共契约。
- Windows 10.0.26100 x64、Python 3.13.3。python -m unittest discover -s tests/TASK-005 -v 通过 7 项。交互桌面 python tests/TASK-005/probe.py 在 144 DPI 通过自建窗口 WGC 测试。环境变量、完整命令、数据和风险见 [报告](../../reports/TASK-005/README.md)。
- Steam 和网页均无用户选定的授权牌桌。两端客户区、DPI、遮挡、最小化、恢复及性能均未测。BLOCKED 期间不合并。
- 恢复时在上述目录先执行 git status -sb，核对分支和已有提交。具备授权目标后恢复 ACTIVE，按报告逐端实测并补齐证据，再交 REVIEW。
