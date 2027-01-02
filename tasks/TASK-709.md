# TASK-709 发行候选离线复建和静态验收

状态 DONE
优先级 P0
模块 release
依赖 TASK-708
工作树 qa-709

## 归属

qa，integration/qa，control 独立复核。

## 委托与独立复核

按 management/orders/TASK-709.json 与 docs/batch39.md 全文执行。仅一级可开窗。禁止再分派、读真实日志、游戏、账号、推理、全测、全局修改、清理、推送、PR、打标签、发布或下阶段。停在 REVIEW，受阻写 BLOCKED。

## 技术选型

- 开发批次：第39批，开源准备第四阶段。
- 用途：本地发行前定向验收。
- 开发语言：Markdown，可用 Python 标准库或 PowerShell 定向核验。
- 运行环境：Windows x64 离线。
- 所属工程：仅本卡验收材料。
- 复用与迁移：使用原 build.cmd 和 Verify.ps1，不动产品或既有脚本。
- 选型例外：无。

## 目标

固定 553544ef3a9d1cf105965696f650abd366ad02bf 干净克隆离线复建，按 RELEASE.md 和本批要求完成静态检查和本地草稿。

## 写入范围

本卡、progress/handoffs/TASK-709.md、reports/TASK-709/ 和必要 tests/TASK-709/。隔离工作副本放本任务树 scratch 下。

## 验收

覆盖 docs/batch39.md 全部非窗口要求，记录复建命令、包摘要、异常、敏感内容筛查、回退与阻断项。只读原始未运行包与指定缓存，严禁输出敏感原文。二级另做主候选复核与逐文件对比。

## 进度

已复建并完成非窗口定向核验。526 项、10 个异常与基准探针及文档检查通过。公开前风险见 reports/TASK-709/README.md。QA 73bca31 与 control c0e84f1 通过，accept 核对 80fdbca3b0eeb5181f8f7e7466f15d6d6b7ef2d7。预合并后复跑 package.py、screen.py 和独立比对，主包与同源复建包 526/526 文件一致。窗口及回退证据见一级报告。仅本地验收，未授权公开。
