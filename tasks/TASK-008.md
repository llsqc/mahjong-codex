# TASK-008 MJAI 逐巡回放

状态 DONE
优先级 P0
模块 replay
依赖 TASK-007
工作树 replay

## 目标
将脱敏事件转换为指定座位的可见前缀。先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/replay/ 及 tests/TASK-008/、reports/TASK-008/、本卡和 progress/handoffs/TASK-008.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
截断后改变未来事件或他家暗牌不影响输入，重复播放可复现。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第三批，独立工作树 .worktrees/replay。实现指定座位逐巡回放、可见前缀投影和未来信息隔离。使用合成或脱敏输入，不上传私人牌谱。局界数据单独建模，不能伪造未知事件。

已完成指定视角的流式前缀投影。7 项合成测试通过，详见 reports/TASK-008/README.md 和 progress/handoffs/TASK-008.md。待总控验收。

总控验收通过。MJAI 可见前缀回放，统一斜杠决策编号并增加回归。
