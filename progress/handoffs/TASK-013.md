# TASK-013 交接

- BLOCKED，dev/task-013，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\hud，基线 6efe53f。
- src/vision/hud/__init__.py 接入 010 Scan 和 007 Observation。按区域识别赛制、局次、四家点数、按钮和读秒，遇 pending 撤回旧值。verify.py 只读验证共享包。
- 同批提交 tests/TASK-013/test_hud.py、reports/TASK-013/README.md、本卡及本交接。无公共依赖变更。总控接入 014 时注意空字典失效、null 未知、空数组确认消失以及换源和新决策 reset 规则。
- Windows 11、Python 3.13.3。使用 ..\env\.venv\Scripts\python.exe -m unittest discover -s tests/TASK-013 -v，合成 12 项通过，010 和 007 回归 27 项通过。详见[报告](../../reports/TASK-013/README.md)。
- 真实验证阻塞。未发布 current.json，无真实模板、带时间戳序列或独立留出。未自行采集、上传、调用云端或更改共享环境。合成测试不代表 Steam 准确率。
- 下次在上述目录先运行 git status -sb，再运行 ..\env\.venv\Scripts\python.exe -m src.vision.hud.verify。待 011 发布后核实同版元数据和可用区域，再按报告接入已核实标签并验证留出。总控勿将空模板或合成模板当作产品配置。
