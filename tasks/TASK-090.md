# TASK-090 回放与诊断

状态 REVIEW
优先级 P0
模块 replay
依赖 TASK-089
工作树 cs-replay

## 目标
C#。迁移离线模拟、复盘和分段统计，使用合成事件。

## 依据
replay/simulation、reviewlog、metrics。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Replay/、dotnet/tests/Replay.Tests/、tests/TASK-090/、reports/TASK-090/、正式任务卡和 progress/handoffs/TASK-090.md。规划工作树 cs-replay。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
固定种子复跑一致，诊断无原始日志、路径和身份，失败也计入统计。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
dev/task-090 基于 110db30。完成合成整局回放、089 逐巡还原、脱敏复盘和分段统计。双赛制 42 窗固定种子复跑一致，限定 Release 连续两次各 24/24。失败记录、差异及限制见[报告](../reports/TASK-090/README.md)与[交接](../progress/handoffs/TASK-090.md)。仅离线，待子总控审核。
