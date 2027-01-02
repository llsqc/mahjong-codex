# TASK-711 轻量版预发布构建与匿名署名

状态 REVIEW
优先级 P0
模块 release
依赖 TASK-710
工作树 qa-711

## 归属

qa，integration/qa，control 独立复核。

## 委托与独立复核

按 management/orders/TASK-711.json、docs/batch41.md 全文执行。仅一级开窗。禁止下派、开窗、安装组件、真实日志、游戏、对局、账号、推理、全测、全局配置、签名、改历史、清理、推送、PR、标签、发布及下阶段。每次提交合并仅本进程设指定匿名身份。止于 REVIEW，受阻写 BLOCKED。

## 技术选型

- 开发批次：第41批。
- 用途：轻量版打包与定向核验。
- 开发语言：PowerShell、MSBuild、Markdown，可用 Python 标准库定向核验。
- 运行环境：Windows x64，已锁定的离线缓存。
- 所属工程：migration/package 统一版。
- 复用与迁移：沿用既有构建与校验，不改业务、客户端界面及旧资料。

## 目标

落实 docs/batch41.md 全部要求。首选一键 Lite v0.1.0-rc.1 本地候选 3，系统 .NET 10 Desktop Runtime x64，保留第40批原包和精确源作回退。落实项目匿名署名、许可声明、隐私与安装说明。

## 写入范围

限委托精确文件、本卡、progress/handoffs/TASK-711.md、reports/TASK-711/、tests/TASK-711/ 定向测试与导出工具。在本树 scratch 隔离复建。不得输出个人信息或敏感匹配原文。

## 验收

核对版本、署名、来源、宿主搜索机制、官方安装与许可、签名状态、隐私、目录和 ZIP、缺件篡改与夹带、匿名导出与链接。尽早给出固定构建源与导出命令。报告命令、结果、摘要、失败和未验项，勿等同公开许可。

## 进度

轻量版固定源码 36de4b9，离线复建和定向 15/15 通过，详见 reports/TASK-711/README.md。匿名主候选由上级另行复核。未签名或发布。
