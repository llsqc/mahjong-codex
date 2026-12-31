# TASK-091 决策与校验

状态 REVIEW
优先级 P0
模块 decision
依赖 TASK-088 TASK-089
工作树 cs-decision

## 目标
C#。实现事实、终局、离线与深度调度，依赖注入参考源和云客户端。

## 依据
decision 全目录。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Decision/、dotnet/tests/Decision.Tests/、tests/TASK-091/、reports/TASK-091/、正式任务卡和 progress/handoffs/TASK-091.md。规划工作树 cs-decision。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
缺参考不发请求，取消、超时、非法返回和迟到不重复展示，双赛制逐巡对照。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
完成规则复算、事实与理由校验、终局顺位、离线排序和深度调度。两轮本卡 Release 各 64/64，仅合成数据和模拟客户端。双赛制逐巡及限制见[报告](../reports/TASK-091/README.md)和[交接](../progress/handoffs/TASK-091.md)。待子总控复验。
