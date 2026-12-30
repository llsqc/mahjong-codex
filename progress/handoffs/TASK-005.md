# TASK-005 交接

- REVIEW，dev/task-005，工作树 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\capture，原基线 ad0fece，本轮独立测试从 e0852f8 接手。
- src/capture/ 提供 Frame v1、Sample、ReplaySource、显式 HWND 选择、Windows Graphics Capture 和脱敏命令行探针。最小化、遮挡可恢复，身份变化或丢失要求重选。网页必须传客户区选区。
- 修改限 src/capture/、tests/TASK-005/、reports/TASK-005/、任务卡及本交接。scratch/ 依赖未跟踪。请总控评估 NumPy 2.3.2、windows-capture 2.0.1 和 opencv-python 5.1.0.95 的统一锁定及分发许可，TASK-007 对齐 Frame 和可选 reason。未改公共契约。
- Windows 10.0.26100 x64、Python 3.13.3。python -m unittest discover -s tests/TASK-005 -v 通过 10 项。自建窗口 144 DPI WGC 测试见原报告。新增 live.py、web.py 和恢复、选区边界回归测试，未改生产源码。
- Steam 唯一窗口 144 DPI、1536×864，30/30 有效，首帧 295.40 ms，后续中位 199.69 ms。中心 768×432 裁切、最小化和遮挡后恢复通过。未确认牌局内容，未关闭用户窗口。命令、实际结果及边界见 [报告](../../reports/TASK-005/README.md)。
- 本轮从 3ce3b54 继续。Chrome 144 DPI，用户确认中央 960×540 游戏区，子窗口及客户区局部读取均为 black，无有效帧。未进行网页 WGC 或全屏采样。用户明确暂缓网页端并要求转 REVIEW，当前评审范围为 Steam 和离线帧源。未宣称双端通过。两屏均 144 DPI，跨缩放仍未验证。请总控按调整后范围评审，网页端待用户恢复需求后再测。
