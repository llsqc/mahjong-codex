# TASK-088 搜索与风险

状态 REVIEW
优先级 P0
模块 math
依赖 TASK-083
工作树 cs-search

## 目标
C#。迁移候选排序、防守、搜索、预计算与预算中止。

## 依据
mahjong/risk、defense、rank、lookahead、search。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Strategy/、dotnet/tests/Strategy.Tests/、tests/TASK-088/、reports/TASK-088/、正式任务卡和 progress/handoffs/TASK-088.md。规划工作树 cs-search。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
同分顺序稳定，缓存冷热一致，固定节点预算下逐项比对风险和排序。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 交付进度
已实现 ISearch、风险与防守、顺位、两巡搜索、后台预计算和预算中止。本卡离线 Release 两轮各 16/16，合成对照差异 0。详见[报告](../reports/TASK-088/README.md)与[交接](../progress/handoffs/TASK-088.md)。待迁移子总控复验。
