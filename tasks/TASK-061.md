# TASK-061 两巡搜索优化与后台缓存

状态 DONE
优先级 P1
模块 math
依赖 TASK-016 TASK-017 TASK-031 TASK-043 TASK-058
工作树 searchpool

## 目标
优化 058，复用重复计算，后台按候选优先级分阶段返回。提供非阻塞查询、版本失效、取消、容量与时间上限，重用完整快照同规则结果，不在调度主线程执行搜索。 先读 [模块设计](../modules/math.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/mahjong/lookahead/、src/mahjong/search/ 及 tests/TASK-061/、reports/TASK-061/、本卡和 progress/handoffs/TASK-061.md。其他路径修改请求交总控。

## 验收
固定样例对照穷举与 058 基线，报告冷暖耗时、命中、完成候选数和截止超限。覆盖 10 ms、零预算、换局、旧结果、关闭释放。不得把部分结果当完整排名；037 后续负责正式接入与打点。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十一批独立工作树 .worktrees/searchpool，基于第十批主线，不依赖同批分支。
已完成后台搜索、完整结果缓存与离线对照。058、061 各 7 项通过。10 ms 未命中未完成候选，详见[报告](../reports/TASK-061/README.md)及[交接](../progress/handoffs/TASK-061.md)。

总控离线验收通过。7 项通过，完整结果按版本复用，未命中短截止可能无完整候选。
