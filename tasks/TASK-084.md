# TASK-084 网页文件与同步

状态 REVIEW
优先级 P0
模块 akagi
依赖 TASK-081 TASK-082
工作树 cs-stream

## 目标
C#。按 12-web-contract 实现增量读取、清洗、代次及同步控制。

## 依据
web/tail、guard。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/WebStream/、dotnet/tests/WebStream.Tests/、tests/TASK-084/、reports/TASK-084/、正式任务卡和 progress/handoffs/TASK-084.md。规划工作树 cs-stream。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
半行、轮换、历史、乱序、损坏重建及同流去重，日志无身份与暗牌。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已实现 Tail 与 Guard。仅合成离线 Release 24/24，冻结 guard 4 例 19 行差异 0。见[报告](../reports/TASK-084/README.md)和[交接](../progress/handoffs/TASK-084.md)。
