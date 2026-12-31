# TASK-012 交接

- BLOCKED，dev/task-012，.worktrees/table，基线 6efe53f。
- src/vision/table/ 实现公共区域模板识别、稳定扫描缓存、鸣牌来源和历史关联、只读共享包探针。tests/TASK-012/ 为自建合成测试。其余变更仅报告、任务卡和本交接，无公共接口改动或新增依赖。
- Windows 共享 env，Python 3.13.3、NumPy 2.3.2、OpenCV 5.1.0。TASK-012 11 项合成、TASK-010 9 项回归通过。命令、输出说明和限制见 [验证报告](../../reports/TASK-012/README.md)。
- 真实探针未找到 current.json。无真实版本和可核验区域，未测 Steam 及独立对局。未采集、未上传、未发布。请总控协调 011 共享批次、牌面模板和背景覆盖。
- 恢复目录 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\table，先运行 git status -sb，再运行 & ..\env\.venv\Scripts\python.exe -B -m src.vision.table.probe。核对同版元数据、可用区域与稳定帧，按报告补测真实布局及留出。
- 总控合并前核对 014 的值结构与历史更新。只对同局完整稳定输入关联被鸣末张，保留原碰来源。不得把合成测试或预检作为真实验收。

## 第十四批更新（优先）

- BLOCKED，dev/task-012 从 4aa4e96 恢复。只修改 probe.py、新增 test_probe.py、报告、交接与原卡。本轮只运行 TASK-012，22/22 合成通过，环境和命令见报告第十四批。
- 只读探针增加版本锁定、遮罩与脱敏检查、区域级稳定和可用计数。无公共接口请求。011 的 f9575d7 交接确认审核输入 EOF，未发布。012 最终复查 current.json 缺失，无版本、无公共区域或独立留出证据。
- 原目录先运行 git status -sb。待总控协调 011 完成新审核并发布，按报告用 --calibration-id 锁定三路同版，核对九区和稳定计数，针对实际数据继续校准并按对局留出。禁止自行补采或用合成坐标替换。

## 第十四批离线补充

- 从 ba9151d 继续，仍 BLOCKED。本次仅离线 TASK-012 26/26 通过。修改 table 识别和探针、两份编号测试、报告、交接及卡片。未读取或写入共享包。
- diagnostics 按九区给出 latest 与 counts。顶层 recognized 不再给无模型区填零。缺失、遮罩、待稳定和拒识不能作为空副露证据。无匹配背景的零前景也拒识。详见报告末节。
- 恢复条件沿用上一节。实测须额外核对背景波动导致的拒识，按最新状态逐区接入。
