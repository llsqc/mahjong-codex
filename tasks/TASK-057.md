# TASK-057 离线手动体验版升级

状态 DONE
优先级 P0
模块 decision
依赖 TASK-017 TASK-018 TASK-020 TASK-034 TASK-050 TASK-051 TASK-052
工作树 practice

## 目标
扩展中文控制台，允许补充牌河、宝牌指示牌、点数、场次、他家立直和副露。展示多个合法候选的向听、进张和分家危险度，支持按显式本地路径保存及重载手动牌局。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/manual/ 及 tests/TASK-057/、reports/TASK-057/、本卡和 progress/handoffs/TASK-057.md。其他路径修改请求交总控。

## 验收
保留无参数交互、--demo、--help、--hand 和 --draw。覆盖中文路径、赤五、牌数冲突、被鸣牌不重复计数、缺失信息降级、损坏文件及往返。回归 050，只做源码控制台测试，合并后总控负责重建 EXE。 限离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第十批独立工作树 .worktrees/practice，基于第九批已验收接口，不依赖同批分支。

已完成扩展输入、候选比较与本地存取。源码离线测试 057 通过 8 项，050 通过 9 项。[验证报告](../reports/TASK-057/README.md) 和 [交接](../progress/handoffs/TASK-057.md) 已就绪，待总控验收并在合并后重建 EXE。

总控离线验收通过。8 项通过，重建 EXE 后已验证候选、危险度和中文路径存档往返。
