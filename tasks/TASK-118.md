# TASK-118 特殊牌型与攻守主题补充库

状态 REVIEW
优先级 P1
模块 replay
依赖 TASK-046 TASK-100 TASK-105
工作树 situations

## 归属与技术选型
第二十批 control，integration/control 负责验收。规划 situations。Windows x64、Python 3.13 标准库，合成测试与对照工具。121 可用独立 C# .NET 10 验收桥。生产实现继续由迁移线负责。先读 docs/18-demo-records.md 及对应已验收依赖。

## 目标
独立设计两赛制各至少 8 个逐事件局部场景，含立直压力、吃碰杠、过荣、七对、末局顺位和反例。用现有规则核对动作和拒绝依据。以 partial 明示片段，单独目录和索引，禁止充当 117 整场。给 205 提供可演示要点。

## 写入范围
仅 tests/TASK-118/、reports/TASK-118/、本卡、progress/handoffs/TASK-118.md。scratch 仅本树临时使用。禁止改共享接口、src、dotnet、migration 或其他工作树。仅合成与模拟。禁止实机、抓窗、真实日志、凭据、账号额度、推理、网络服务、全局测试、推送与发布。

## 验收
python -B -m unittest discover -s tests/TASK-118 -v 全部通过且无跳过。记录正反例、复现命令、来源、限制和接入方法。报告及交接不得包含私人数据。

## 进度
ACTIVE 616b900。双赛制各 9 段 partial，共 125 事件、31 检查点。10 项离线测试通过，无跳过。090 仅只读核对，整场归 117/121。见[报告](../reports/TASK-118/README.md)及[交接](../progress/handoffs/TASK-118.md)。
