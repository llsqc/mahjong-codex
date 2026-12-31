# TASK-013 交接

- BLOCKED，dev/task-013，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\hud，基线 6efe53f。
- src/vision/hud/__init__.py 接入 010 Scan 和 007 Observation。按区域识别赛制、局次、四家点数、按钮和读秒，遇 pending 撤回旧值。verify.py 只读验证共享包。
- 同批提交 tests/TASK-013/test_hud.py、reports/TASK-013/README.md、本卡及本交接。无公共依赖变更。总控接入 014 时注意空字典失效、null 未知、空数组确认消失以及换源和新决策 reset 规则。
- Windows 11、Python 3.13.3。使用 ..\env\.venv\Scripts\python.exe -m unittest discover -s tests/TASK-013 -v，合成 12 项通过，010 和 007 回归 27 项通过。详见[报告](../../reports/TASK-013/README.md)。
- 真实验证阻塞。未发布 current.json，无真实模板、带时间戳序列或独立留出。未自行采集、上传、调用云端或更改共享环境。合成测试不代表 Steam 准确率。
- 下次在上述目录先运行 git status -sb，再运行 ..\env\.venv\Scripts\python.exe -m src.vision.hud.verify。待 011 发布后核实同版元数据和可用区域，再按报告接入已核实标签并验证留出。总控勿将空模板或合成模板当作产品配置。

## 第十四批交接

- BLOCKED，从本分支 4d7ebd8 继续，保留第五批记录。本轮更新原有六个文件，未改共享接口。
- 只读验证新增 --batch 锁定、区域与文件校验、缺失及遮罩诊断，点数支持显式四向旋转。上述 TASK-013 命令 18 项合成测试通过，本轮未跑全局测试。
- 011 的 f9575d7 记录本轮采集阻塞。共享根多次复查无 current.json，无可用版本、真实 HUD 区域或独立留出。未抓窗、写共享目录或调用云端。
- 下次仍先 git status -sb。待 011 发布，按[报告](../../reports/TASK-013/README.md)第十四批命令锁定同一版本，检查 diagnostics，再依据已核实的朝向和标签验证真实读数。

## 第十四批离线续作

- BLOCKED，dev/task-013 从 b4e5387 续作。原六个文件内增加静态局况逐字段标签核对和可选动态截止。无公共文件或依赖改动。
- 上述 TASK-013 离线命令 24 项通过。未使用真实包、抓窗、启动游戏或调用云端。真实静态、动态、独立留出均未测。
- 下次先 git status -sb。待总控恢复后，按[报告](../../reports/TASK-013/README.md)使用指定批次与已核实标签单独核对局况。静态读秒永无截止。动态调用仅在连续单调时基下启用 live_clock，使用 deadline_ms(now_ms)，遇 None 清除旧估计。0.90 和 1000 ms 待真实序列验证。
