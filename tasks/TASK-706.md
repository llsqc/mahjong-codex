# TASK-706 纯净克隆一键构建本地统一日志版候选

状态 DONE
优先级 P0
模块 release
依赖 -
工作树 qa-706

## 归属

qa，integration/qa。QA 二级复验后交 control 独立复核。只做 docs/batch36.md 第一阶段。

## 委托与独立复核

按 management/orders/TASK-706.json。非 UI，唯一三级限本卡。停在 REVIEW，遇阻 BLOCKED。禁止全测、外发、开窗、真实日志、实机、游戏、账户、推理、070、清理旧资料、全局改动、推送发布、再派单或下一阶段。

## 技术选型

- 开发批次：第36批第一阶段。
- 用途：开发工具，本地生成交付候选。
- 开发语言：CMD 入口与 PowerShell 编排，Python 仅复用既有演示生成和测试。
- 运行环境：Windows x64，.NET SDK 10.0.405。说明最小先决条件。
- 所属工程：migration/package/，根 build.cmd。
- 复用与迁移：复用 TASK-228 的 -Task228 -Unified、既有演示生成和锁定还原，不改产品或旧换机流程。
- 选型例外：无，不增加用户端依赖。

## 目标

新克隆仅运行 build.cmd。可再生缓存与源码、历史、输出分离。仅可信本机或官方固定哈希开发依赖，执行前验证。dist 每次新目录、ZIP、SHA256，不覆盖。文档写完整命令、离线准备、恢复与失败边界。

## 写入范围

仅委托精确路径、本卡、progress/handoffs/TASK-706.md、tests/TASK-706/、reports/TASK-706/。无需用满授权路径。既有资料只读。临时测试仅本任务隔离目录。

## 验收

按 docs/batch36.md，在无共享旧输出的本地纯净克隆核验空缓存、重复构建、损坏输入、统一入口、479项运行时、20份演示、15个项目程序集、ZIP解压及哈希、路径与私有内容。记录命令、通过数、失败、输入来源与未测项。未验证的在线流程不得报通过。

## 进度

已实现一键构建、隔离缓存、离线复建和校验。见 reports/TASK-706/README.md，QA 与 control 已分别通过 b9842189d9ea024be64d1c3838df482721e2dee6，accept 成功。路线合并时已核对构建输入与开发 SHA 无差异。使用 tests/TASK-706/verify.py 和 migration/package/Verify.ps1 对冷、热两个独立输出复测，均通过524项，详见 management/reviews/qa/TASK-706/ 下同 SHA 报告。仅完成本地构建第一阶段，未发布。
