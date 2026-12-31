# TASK-058 两巡搜索与牌形评估

状态 REVIEW
优先级 P1
模块 math
依赖 TASK-016 TASK-017 TASK-018 TASK-031 TASK-043
工作树 lookahead

## 目标
实现独立的有界两巡牌效搜索。比较当前舍牌后不同摸牌及后续舍牌对向听、有效进张和听牌形状的影响，区分赤五。提供单调时钟截止、取消和确定性计算量上限，默认不阻塞主决策。 先读 [模块设计](../modules/math.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/mahjong/lookahead/ 及 tests/TASK-058/、reports/TASK-058/、本卡和 progress/handoffs/TASK-058.md。其他路径修改请求交总控。

## 验收
用小规模穷举对照，比较同向听不同牌形，覆盖不可见余量、零预算、超时、取消及未完成标记。报告冷暖耗时与覆盖范围，不能把未见张数当作真实牌山概率。037 后续负责后台与打点接入。 限离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第十批独立工作树 .worktrees/lookahead，基于第九批已验收接口，不依赖同批分支。
两巡搜索与离线验证完成，7 项通过。详见 [报告](../reports/TASK-058/README.md) 和 [交接](../progress/handoffs/TASK-058.md)。后台调度和打点留给 TASK-037。
