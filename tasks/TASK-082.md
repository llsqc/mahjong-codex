# TASK-082 跨语言对照工具

状态 REVIEW
优先级 P0
模块 replay
依赖 TASK-081
工作树 cs-parity

## 目标
C#。实现 xUnit 共享断言、固定时间、规范化 JSON 及差异报告，供各卡引用。

## 依据
080 样本清单。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Parity/、dotnet/tests/Parity.Tests/、tests/TASK-082/、reports/TASK-082/、正式任务卡和 progress/handoffs/TASK-082.md。规划工作树 cs-parity。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
故意改动动作、分数和顺序均能定位首个差异，相同样本重复执行稳定。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
共享断言、清单加载、规范化和手动时钟已完成。限定 Release 连续两次 18/18，差异路径符合预期。夹具完整性与业务复验分列，见[报告](../reports/TASK-082/README.md)和[交接](../progress/handoffs/TASK-082.md)。
