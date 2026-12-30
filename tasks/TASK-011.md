# TASK-011 手牌与赤五识别

状态 ASSIGNED
优先级 P0
模块 vision
依赖 TASK-010
工作树 hand

## 目标
区分手牌、摸牌、赤牌与动画。先读 [模块设计](../modules/vision.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/vision/hand/ 及 tests/TASK-011/、reports/TASK-011/、本卡和 progress/handoffs/TASK-011.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
分端报告整手准确率、拒识率和混淆样例。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第五批 .worktrees/hand。你是唯一采集负责人。除本卡外授权向共享目录写本地数据包。实现手牌识别和可复用的选窗、脱敏裁切与校准发布工具。检查共享目录 CAPTURE_READY 标记，存在后才采集；没有标记先离线开发，结束前再查。实测受阻向总控报告，勿让用户重复开窗。 按 docs/10-steam-calibration.md 共享标定。
