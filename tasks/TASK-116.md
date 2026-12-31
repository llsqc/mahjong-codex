# TASK-116 确定性牌山及合成比赛生成

状态 REVIEW
优先级 P0
模块 replay
依赖 TASK-044 TASK-046 TASK-105
工作树 matchgen

## 归属与技术选型
第二十批 control，integration/control 负责验收。规划 matchgen。Windows x64、Python 3.13 标准库，合成测试与对照工具。121 可用独立 C# .NET 10 验收桥。生产实现继续由迁移线负责。先读 docs/18-demo-records.md 及对应已验收依赖。

## 目标
实现 generate.py 的 generate(seed, format) 返回完整 v1 记录，内部维护四家合法牌山、发摸切和每局结算，输出只见自家。支持两赛制、固定种子复现、可选批量 1000 场统计，避免千场原始数据入库。测试赤五配额、抢占牌张、顺序和点数守恒。与117分工为广度随机回归，不直接编写20场精选库。

## 写入范围
仅 tests/TASK-116/、reports/TASK-116/、本卡、progress/handoffs/TASK-116.md。scratch 仅本树临时使用。禁止改共享接口、src、dotnet、migration 或其他工作树。仅合成与模拟。禁止实机、抓窗、真实日志、凭据、账号额度、推理、网络服务、全局测试、推送与发布。

## 验收
python -B -m unittest discover -s tests/TASK-116 -v 全部通过且无跳过。记录正反例、复现命令、来源、限制和接入方法。报告及交接不得包含私人数据。

## 进度
已完成双赛制生成、千场统计及 4 项离线测试。冻结 C# 090 实测 20 场共 128 局，每局有本人决策。详见 [报告](../reports/TASK-116/README.md) 和 [交接](../progress/handoffs/TASK-116.md)。待总控复验。
