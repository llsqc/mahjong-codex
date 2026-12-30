# TASK-005 交接

- BLOCKED，dev/task-005，工作树 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\capture，原基线 ad0fece，本轮独立测试从 e0852f8 接手。
- src/capture/ 提供 Frame v1、Sample、ReplaySource、显式 HWND 选择、Windows Graphics Capture 和脱敏命令行探针。最小化、遮挡可恢复，身份变化或丢失要求重选。网页必须传客户区选区。
- 修改限 src/capture/、tests/TASK-005/、reports/TASK-005/、任务卡及本交接。scratch/ 依赖未跟踪。请总控评估 NumPy 2.3.2、windows-capture 2.0.1 和 opencv-python 5.1.0.95 的统一锁定及分发许可，TASK-007 对齐 Frame 和可选 reason。未改公共契约。
- Windows 10.0.26100 x64、Python 3.13.3。python -m unittest discover -s tests/TASK-005 -v 通过 8 项。自建窗口 144 DPI WGC 测试见原报告。本轮新增 tests/TASK-005/live.py 和瞬时故障恢复回归测试，未改生产源码。
- Steam 唯一窗口 144 DPI、1536×864，30/30 有效，首帧 295.40 ms，后续中位 199.69 ms。中心 768×432 裁切、最小化和遮挡后恢复通过。未确认牌局内容，未关闭用户窗口。命令、实际结果及边界见 [报告](../../reports/TASK-005/README.md)。
- BLOCKED 期间不合并。两屏均 144 DPI，缺不同缩放切换证据。无明确网页雀魂窗口，网页全部未测。恢复前核实分支、独占和目标，转 ACTIVE，使用已授权网页专窗限定游戏区，补齐双端验证后再交 REVIEW。
