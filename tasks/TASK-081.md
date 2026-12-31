# TASK-081 领域模型和接口

状态 REVIEW
优先级 P0
模块 control
依赖 TASK-079 TASK-080
工作树 cs-domain

## 目标
C#。定义不可变快照、动作、参考、事实、时间单位、时钟、取消、各模块接口和模拟对象。

## 依据
domain、contracts/、docs/12-web-contract.md。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Domain/、dotnet/tests/Domain.Tests/、tests/TASK-081/、reports/TASK-081/、正式任务卡和 progress/handoffs/TASK-081.md。规划工作树 cs-domain。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
v1 样例双向序列化，校验非法编号、未知赛制、空值及历史兼容，提供下游签名表。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
dev/task-081 基线 53619f0。完成不可变 v1 模型、双来源本地会话、模块端口、模拟与限定验证。Release 50/50，080 领域三例与样例往返符合预期。仅合成数据，未实测。详见[下游接口与报告](../reports/TASK-081/README.md)及[交接](../progress/handoffs/TASK-081.md)。等待 C# 子总控复验。
