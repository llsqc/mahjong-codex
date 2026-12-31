# TASK-092 网页建议匹配

状态 REVIEW
优先级 P0
模块 akagi
依赖 TASK-084 TASK-089
工作树 cs-match

## 目标
C#。唯一关联触发事件、座位、代次和合法动作，等待有界。

## 依据
web/match。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/WebMatch/、dotnet/tests/WebMatch.Tests/、tests/TASK-092/、reports/TASK-092/、正式任务卡和 progress/handoffs/TASK-092.md。规划工作树 cs-match。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
先到响应、歧义、重复、跨代与已取消响应均按约定处理。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已实现 IMatcher。Release 48/48，080 match 七组 67 行差异 0。见[报告](../reports/TASK-092/README.md)及[交接](../progress/handoffs/TASK-092.md)。等待子总控复验。
