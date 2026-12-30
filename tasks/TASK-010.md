# TASK-010 分区定位与帧差

状态 DONE
优先级 P0
模块 vision
依赖 TASK-005 TASK-007
工作树 regions

## 目标
适配窗口比例，定位手牌、牌河、按钮、点数和时钟。先读 [模块设计](../modules/vision.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/vision/regions/ 及 tests/TASK-010/、reports/TASK-010/、本卡和 progress/handoffs/TASK-010.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
缩放、遮挡恢复、全量与增量输出对比。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第四批，独立工作树 .worktrees/regions。仅适配 Steam，网页版暂缓。以合成桌面帧、离线帧源验证定位和帧差，遵守 005 到 010 帧边界，覆盖 DPI、缩放、负坐标、遮挡恢复和缓存失效。不截全屏、不操作游戏，不把合成分区当真实校准。
已完成 Steam 离线分区、帧差、稳定发布及缓存恢复。合成测试 9 项、依赖回归 21 项通过。真实校准未验证，详见[报告](../reports/TASK-010/README.md)与[交接](../progress/handoffs/TASK-010.md)。

总控验收通过。离线区域定位和帧差测试通过，真实 Steam 布局待校准。
