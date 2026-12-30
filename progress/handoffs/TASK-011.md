# TASK-011 交接

- BLOCKED，dev/task-011，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\hand，基线 6efe53f。
- 已完成 src/vision/hand/ 的 005 唯一选窗与一次性采集、脱敏和原子发布、010 稳定分区接入、赤五及摸牌整手识别、离线独立评估。另改 tests/TASK-011/、reports/TASK-011/、本卡与交接。无公共接口变更请求。
- Windows 11，env 工作树 Python 3.13.3。运行 ../env/.venv/Scripts/python.exe -B -m unittest discover -s tests/TASK-011 -v，12 项通过。合成 36/37 正确、1/37 拒识，未误认。详见 reports/TASK-011/README.md。
- 给总控：共享目录未见 CAPTURE_READY 或 current.json，未采集、未发布。真实版本、分辨率与 DPI 未知，0 帧，无可用区域。Steam 整手准确率、拒识、混淆和时延均未测。网页暂缓。请勿将合成结果作为实测验收，012、013 不另采集。
- 恢复时在上述目录先运行 Get-ChildItem ../../scratch/calibration/steam-v1 -Force。总控已确认就绪且标记存在后，由 011 按报告单次采集。多区域优先本机人工审核，自动检测仅支持手牌。版本发布后通知两路读取同一批次。另需按对局隔离的真实人工标签，运行报告中的 evaluate 命令后补验收。
- 仅本地提交，未合并或推送。总控合并时保留 005、010 依赖，切换批次须重建识别器。
