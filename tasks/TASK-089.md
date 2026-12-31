# TASK-089 事件和牌局状态

状态 REVIEW
优先级 P0
模块 state
依赖 TASK-087
工作树 cs-state

## 目标
C#。统一事件前缀、记忆、手动快照与网页事件还原。

## 依据
replay 根模块、state/memory、manual、web/state。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/GameState/、dotnet/tests/GameState.Tests/、tests/TASK-089/、reports/TASK-089/、正式任务卡和 progress/handoffs/TASK-089.md。规划工作树 cs-state。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
四座位轮转、鸣牌、跨局重置、丢事件及未知状态停用，逐巡快照一致。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已提交复核。081 跟踪、记忆、手动快照、结构化观测、087 规则及局初标记已实现。限定离线测试 29/29，080/082 五组对照无差异。详见 reports/TASK-089/README.md 与 progress/handoffs/TASK-089.md。未实测。
