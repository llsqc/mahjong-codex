# TASK-120 决策对比与复盘注释生成

状态 REVIEW
优先级 P0
模块 replay
依赖 TASK-064 TASK-107 TASK-110 TASK-111 TASK-114
工作树 reviewnotes

## 归属与技术选型
第二十批 control，integration/control 负责验收。规划 reviewnotes。Windows x64、Python 3.13 标准库，合成测试与对照工具。121 可用独立 C# .NET 10 验收桥。生产实现继续由迁移线负责。先读 docs/18-demo-records.md 及对应已验收依赖。

## 目标
实现 notes.py 的 annotate(record) 返回 v1 annotations 列表，基于有限可见前缀逐巡生成合成推荐、备选、分歧理由和实际动作回看，模拟来源明确。无合法证据保留 unknown，未来事件只用于复盘实打，不泄漏给推荐。用044转换样本验证两赛制、错巡隔离和不可见信息。输出给205的接入示例，不写117目录。

## 写入范围
仅 tests/TASK-120/、reports/TASK-120/、本卡、progress/handoffs/TASK-120.md。scratch 仅本树临时使用。禁止改共享接口、src、dotnet、migration 或其他工作树。仅合成与模拟。禁止实机、抓窗、真实日志、凭据、账号额度、推理、网络服务、全局测试、推送与发布。

## 验收
python -B -m unittest discover -s tests/TASK-120 -v 全部通过且无跳过。记录正反例、复现命令、来源、限制和接入方法。报告及交接不得包含私人数据。

## 交付进度
ACTIVE db23c69。已提交范围见[报告](../reports/TASK-120/README.md)与[交接](../progress/handoffs/TASK-120.md)。12 项离线测试通过，无跳过。20 份 044 派生样本用于隔离验证。117 正式库及 C# 090 逐场重放待 121 集成验收。
