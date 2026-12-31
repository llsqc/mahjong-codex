# TASK-083 基础牌效

状态 REVIEW
优先级 P0
模块 math
依赖 TASK-081 TASK-082
工作树 cs-tiles

## 目标
C#。迁移牌编码、三类向听、有效牌和缓存。

## 依据
mahjong/shanten、ukeire、cache。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Tiles/、dotnet/tests/Tiles.Tests/、tests/TASK-083/、reports/TASK-083/、正式任务卡和 progress/handoffs/TASK-083.md。规划工作树 cs-tiles。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
赤五归一、已见张、副露、四枚上限、冷热缓存同值。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已实现三类向听、有效牌、已见牌、实体候选及缓存。本卡 Release 两轮各 20/20，080 合成样本 6 条冷热对照无差异。副露精确计算请使用快照入口，详见[报告](../reports/TASK-083/README.md)和[交接](../progress/handoffs/TASK-083.md)。
