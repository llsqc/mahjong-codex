# TASK-025 交接

- REVIEW，dev/task-025，基线 101a1b8，目录 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\overlay。下次先执行 `git status -sb`。
- src/overlay/ 下实现标准窗口、版本与截止检查、合成牌桌入口。复用 src.domain 的 Request 和 Answer，应用层展示数据仅在本模块定义。无共享接口或依赖改动。
- tests/TASK-025/ 下提供隔离桌面测试。Windows 11、Python 3.13.3、PySide6 6.12.1 下两组缩放各 4 项通过。原生穿透恢复问题已修复。详见[报告与命令](../../reports/TASK-025/README.md)。
- 仅提交上述源码、测试、报告、本卡与交接，无另留文件。总控复核后合并。后续宿主按报告接入目标状态，保证失焦时同步失效。物理触摸、混合 DPI 跨屏实拖及真实客户端尚未测，未干扰 005。
