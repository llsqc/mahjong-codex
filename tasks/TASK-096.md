# TASK-096 Windows 应用组装

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-085 TASK-090 TASK-093 TASK-094 TASK-095
工作树 cs-host

## 目标
C#。组合根接线、启动自检、模式切换、错误提示和退出；未验证入口默认关闭。

## 依据
开发计划书.md、docs/02-architecture.md。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/App/、dotnet/tests/App.Tests/、tests/TASK-096/、reports/TASK-096/、正式任务卡和 progress/handoffs/TASK-096.md。规划工作树 cs-host。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
注入假外设运行无窗口生命周期测试，切源撤销在途决策，退出无遗留假进程。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已替换启动占位，实机入口保持关闭。无窗口组装、双向切换、失效清屏、取消、退出和独立回放限定验证 17/17 通过，WPF 只编译。见[报告](../reports/TASK-096/README.md)及[交接](../progress/handoffs/TASK-096.md)。
