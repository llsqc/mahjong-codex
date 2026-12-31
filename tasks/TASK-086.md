# TASK-086 云端客户端

状态 REVIEW
优先级 P0
模块 codex
依赖 TASK-081 TASK-082
工作树 cs-client

## 目标
C#。迁移紧凑请求、消息解析、取消及故障分类，模拟传输。

## 依据
codex_client。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Codex/、dotnet/tests/Codex.Tests/、tests/TASK-086/、reports/TASK-086/、正式任务卡和 progress/handoffs/TASK-086.md。规划工作树 cs-client。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
断连、迟到、错误编号、额度未知均安全终止，无真实请求或凭据。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已实现紧凑请求、模拟 App Server 消息关联、取消截止与故障分类。Release 51/51 通过，仅合成与内存模拟。见[报告](../reports/TASK-086/README.md)及[交接](../progress/handoffs/TASK-086.md)。
