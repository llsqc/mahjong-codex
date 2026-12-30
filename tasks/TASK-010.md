# TASK-010 分区定位与帧差

状态 TODO
优先级 P0
模块 vision
依赖 TASK-005 TASK-007
工作树 -

## 目标
适配窗口比例，定位手牌、牌河、按钮、点数和时钟。先读 [模块设计](../modules/vision.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/vision/regions/ 及 tests/TASK-010/、reports/TASK-010/、本卡和 progress/handoffs/TASK-010.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
缩放、遮挡恢复、全量与增量输出对比。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
