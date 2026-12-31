# TASK-093 网页离线闭环

状态 REVIEW
优先级 P0
模块 akagi
依赖 TASK-086 TASK-091 TASK-092
工作树 cs-web

## 目标
C#。组装真实 C# 文件、状态、匹配、决策模块及模拟云传输，提供无界面回放入口。

## 依据
web/flow、docs/12-web-contract.md。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/WebFlow/、dotnet/tests/WebFlow.Tests/、tests/TASK-093/、reports/TASK-093/、正式任务卡和 progress/handoffs/TASK-093.md。规划工作树 cs-web。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
合成日志双赛制跑通，历史和失同步零展示，跨轮取消，时限从发现起算。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已接通 084、089、092、091 与 086 模拟传输。双赛制合成临时文件限定测试 20/20，含跨局、去重、迟到、取消和失同步恢复。重复行造成的窗口关闭见[报告](../reports/TASK-093/README.md)。交子总控复验，未实测。
