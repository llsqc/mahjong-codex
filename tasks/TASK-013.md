# TASK-013 局况与操作时钟识别

状态 BLOCKED
优先级 P0
模块 vision
依赖 TASK-010
工作树 hud

## 目标
识别赛制、场次、点棒、按钮、倒计时。先读 [模块设计](../modules/vision.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/vision/hud/ 及 tests/TASK-013/、reports/TASK-013/、本卡和 progress/handoffs/TASK-013.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
覆盖未知赛制、多个按钮、读秒抖动及按钮消失。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第五批 .worktrees/hud。仅使用共享数据包和自建合成输入。提取场次、赛制、点数、按钮与倒计时，覆盖读秒抖动、消失及未知值。不得自行抓窗或另建真实标定。 按 docs/10-steam-calibration.md 共享标定。

第五批已接入 Scan 和 Observation，合成 12 项及回归 27 项通过。共享 current.json 未发布，Steam 模板校准与独立留出验证阻塞。见[报告](../reports/TASK-013/README.md)与[交接](../progress/handoffs/TASK-013.md)。

第十四批从 4d7ebd8 恢复，完善共享包锁定、区域诊断及点数方向处理。TASK-013 合成测试 18 项通过。011 记录本轮采集阻塞，复查无 current.json，真实校准和独立留出仍未测。

第十四批离线续作从 b4e5387 开始。静态局况可逐字段核对，动态截止默认关闭，缺失、低置信或过期时无有效截止。TASK-013 离线 24 项通过。真实校准、动态时钟和独立留出仍 BLOCKED。
