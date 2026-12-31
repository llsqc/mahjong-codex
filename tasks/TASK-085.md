# TASK-085 本地引擎适配

状态 REVIEW
优先级 P0
模块 akagi
依赖 TASK-081 TASK-082
工作树 cs-worker

## 目标
C#。保留 Rust 二进制边界，封装启动、逐巡输入、响应关联与退出。

## 依据
akagi/*.py、akagi/*.rs 只读。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Akagi/、dotnet/tests/Akagi.Tests/、tests/TASK-085/、reports/TASK-085/、正式任务卡和 progress/handoffs/TASK-085.md。规划工作树 cs-worker。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
只用假进程验证超时、错序、异常退出和新局隔离，记录协议版本。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已交付 ILocalWorker 常驻协议适配、完整前缀重放与假进程测试。仅本卡 Release 两遍 27/27，未运行实际 worker。开局及标记提供方式见[报告](../reports/TASK-085/README.md)和[交接](../progress/handoffs/TASK-085.md)。
