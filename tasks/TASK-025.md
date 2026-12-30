# TASK-025 置顶悬浮窗

状态 DONE
优先级 P0
模块 ui
依赖 TASK-006 TASK-007
工作树 overlay

## 目标
标准布局、置顶、拖动、穿透、暂停与隐藏。先读 [模块设计](../modules/ui.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/overlay/ 及 tests/TASK-025/、reports/TASK-025/、本卡和 progress/handoffs/TASK-025.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
双 DPI、焦点不被抢走、来源标记、失效立即清空。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第三批，独立工作树 .worktrees/overlay。实现可独立运行的 PySide6 标准悬浮窗和合成数据演示，测试置顶、DPI、拖动、穿透、失焦清除及不抢焦点。只用自建测试窗口，不能干扰005或捕获游戏。可只读调用主项目 .worktrees/env/.venv/Scripts/python.exe，不更改环境。

已实现标准悬浮窗及合成演示。隔离桌面两组 Qt 缩放各 4 项通过。物理触摸及混合 DPI 跨屏实拖未测。见[报告](../reports/TASK-025/README.md)与[交接](../progress/handoffs/TASK-025.md)。

总控验收通过。标准悬浮窗，允许空风格并验证两组缩放。
