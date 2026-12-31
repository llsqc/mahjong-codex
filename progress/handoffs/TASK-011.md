# TASK-011 交接

- BLOCKED，dev/task-011，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\hand，基线 6efe53f。
- 已完成 src/vision/hand/ 的 005 唯一选窗与一次性采集、脱敏和原子发布、010 稳定分区接入、赤五及摸牌整手识别、离线独立评估。另改 tests/TASK-011/、reports/TASK-011/、本卡与交接。无公共接口变更请求。
- Windows 11，env 工作树 Python 3.13.3。运行 ../env/.venv/Scripts/python.exe -B -m unittest discover -s tests/TASK-011 -v，12 项通过。合成 36/37 正确、1/37 拒识，未误认。详见 reports/TASK-011/README.md。
- 给总控：共享目录未见 CAPTURE_READY 或 current.json，未采集、未发布。真实版本、分辨率与 DPI 未知，0 帧，无可用区域。Steam 整手准确率、拒识、混淆和时延均未测。网页暂缓。请勿将合成结果作为实测验收，012、013 不另采集。
- 恢复时在上述目录先运行 Get-ChildItem ../../scratch/calibration/steam-v1 -Force。总控已确认就绪且标记存在后，由 011 按报告单次采集。多区域优先本机人工审核，自动检测仅支持手牌。版本发布后通知两路读取同一批次。另需按对局隔离的真实人工标签，运行报告中的 evaluate 命令后补验收。
- 仅本地提交，未合并或推送。总控合并时保留 005、010 依赖，切换批次须重建识别器。

## 第十四批更新（优先于上文）

- BLOCKED，延续 dev/task-011，恢复基线 0f37c86。仅修改本卡、交接、报告、capture.py、package.py 和本任务测试。
- 已消费总控标记，唯一 Steam 客户区 1864×1048，144 DPI，采集 3 帧。未能确认手牌、牌河和中央，终端审核输入 EOF。未发布，无 calibration_id、无有效区域。不得以本次捕获作为校准或准确率证据。012、013 不另采集。
- 现默认 OpenCV 本机菜单审核。14 项任务测试通过，合成 36/37 正确，1/37 拒识。新菜单实机未验。操作、命令与限制见 reports/TASK-011/README.md 第十四批。
- 在原工作树先检查 Get-ChildItem ../../scratch/calibration/steam-v1 -Force。仅在总控另行确认实际牌桌显示完整且允许新的一组、审核人员就位、有新标记后，011 执行 ../env/.venv/Scripts/python.exe -B -m src.vision.hand.capture --review。此前不重抓。

## 第十四批离线改进（当前）

BLOCKED，dev/task-011 从 f9575d7 继续。上次审核在手牌界面之后退出，旧日志无法区分 Esc 和窗口关闭，未发布。本轮未采集。新增 src/vision/hand/review.py，调整 capture.py、任务测试、报告、卡和交接。中文 Tk 单窗口替代旧键盘菜单，预检失败保留标记，撤销可恢复旧框，退出与发布均默认否。只在明确批准后发布。

原 hand 工作树第一条命令 git status -sb。按 reports/TASK-011/README.md 文末复现，交互环境隐藏 Tk 合成测试 19 项通过，沙箱无法加载 init.tcl。仍缺人工实机审核和独立留出，未获新授权及标记前不再抓窗。无公共接口变更，未合并、未推送。
