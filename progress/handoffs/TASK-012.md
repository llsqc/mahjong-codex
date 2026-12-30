# TASK-012 交接

- BLOCKED，dev/task-012，.worktrees/table，基线 6efe53f。
- src/vision/table/ 实现公共区域模板识别、稳定扫描缓存、鸣牌来源和历史关联、只读共享包探针。tests/TASK-012/ 为自建合成测试。其余变更仅报告、任务卡和本交接，无公共接口改动或新增依赖。
- Windows 共享 env，Python 3.13.3、NumPy 2.3.2、OpenCV 5.1.0。TASK-012 11 项合成、TASK-010 9 项回归通过。命令、输出说明和限制见 [验证报告](../../reports/TASK-012/README.md)。
- 真实探针未找到 current.json。无真实版本和可核验区域，未测 Steam 及独立对局。未采集、未上传、未发布。请总控协调 011 共享批次、牌面模板和背景覆盖。
- 恢复目录 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\table，先运行 git status -sb，再运行 & ..\env\.venv\Scripts\python.exe -B -m src.vision.table.probe。核对同版元数据、可用区域与稳定帧，按报告补测真实布局及留出。
- 总控合并前核对 014 的值结构与历史更新。只对同局完整稳定输入关联被鸣末张，保留原碰来源。不得把合成测试或预检作为真实验收。
