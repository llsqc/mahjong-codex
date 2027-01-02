# TASK-707 统一日志版许可隐私与本地发行验收

状态 DONE
优先级 P0
模块 release
依赖 TASK-706
工作树 qa-707

## 归属

qa，integration/qa，QA 二级复验后交 control 独立复核。仅 docs/batch37.md 授权范围。

## 委托与独立复核

按 management/orders/TASK-707.json，非 UI。执行者停在 REVIEW，阻塞写 BLOCKED。禁止分派、全测、实机、开窗、游戏、真实日志、推理、账户、全局修改、清理既有资料、推送、发布或后续阶段。仅可联网读取官方许可原文及取前阶段固定开发依赖。

## 技术选型

- 开发批次：第37批开源准备第二阶段。
- 用途：本地构建交付与核验。
- 开发语言：PowerShell 复用原打包链，Python 仅作定向测试。许可及说明采用纯文本或 Markdown。
- 运行环境：Windows x64，SDK 10.0.405，既有开发工具。
- 所属工程：migration/package/ 与根文档，测试在 tests/TASK-707/。
- 复用与迁移：沿用 TASK-706 和 -Task228 -Unified。不改产品、旧版回归契约、管理脚本。
- 选型例外：无新增用户依赖。

## 目标

按官方 Apache-2.0 正文说明可授权部分，实际核对 runtime、外部依赖、训练与模型边界。按源码核实数据读取、发送、存储和删除范围。写明版本、草稿、验收、复核、回退及公开前未决项。本地统一版随包提供许可与隐私，消除旧入口和 RC3 误导，保留历史构建。

## 写入范围

仅独立委托精确路径、本卡、progress/handoffs/TASK-707.md、tests/TASK-707/、reports/TASK-707/。临时合成输入与产物仅在本卡隔离目录。不必用满授权路径。

## 验收

按 docs/batch37.md 全文。纯净克隆构建和复建，核对真实源文件、目录与 ZIP 全集和哈希、20份演示、479份运行时、15个程序集以及唯一根入口。缺件、篡改、额外文件均须明确拒绝。记录命令、实测数、证据、失败与限制，不作正式许可或发布结论。

## 进度

开发完成。统一包离线冷、热构建与清单复核各 2/2，定向探针 10/10。见 reports/TASK-707/README.md。QA 与 control 已独立通过 cca722ecf8f1346cc97635e43573a7c26547e6ba，accept 成功。合并时已核对构建输入与审核提交一致，LICENSE 与官方正文一致。tests/TASK-706/verify.py 和 migration/package/Verify.ps1 -TrustedZipHash 分别复测冷、热两包，均通过526项。见 management/reviews/qa/TASK-707/ 同 SHA 报告。仅本地候选，尚未发布。
