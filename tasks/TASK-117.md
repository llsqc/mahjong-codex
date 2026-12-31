# TASK-117 20 场精选完整展示牌局

状态 REVIEW
优先级 P0
模块 replay
依赖 TASK-044 TASK-046 TASK-105 TASK-106 TASK-107
工作树 showcase

## 归属与技术选型
第二十批 control，integration/control 负责验收。规划 showcase。Windows x64、Python 3.13 标准库，合成测试与对照工具。121 可用独立 C# .NET 10 验收桥。生产实现继续由迁移线负责。先读 docs/18-demo-records.md 及对应已验收依赖。

## 目标
最高优先级。独占 tests/TASK-117/matches/，提交 demo-01.json 至 demo-20.json 共 20 份完整 v1 牌谱及可复现构造脚本。严格按冻结文档赛制和主题。每场开局、每局完整事件、合法且说明依据的结算、终场点数；手牌与打牌过程丰富，不能仅换ID、改分数或复制044，保持有意义的手切与进张变化。优先保证20场全程可回放，真实特殊事件难以覆盖时交接明确缺口，不能假造达标。自测整库可见性、动作、主题证据和唯一性。可用项目既有规则，禁止依赖同批未交付代码。

## 写入范围
仅 tests/TASK-117/、reports/TASK-117/、本卡、progress/handoffs/TASK-117.md。scratch 仅本树临时使用。禁止改共享接口、src、dotnet、migration 或其他工作树。仅合成与模拟。禁止实机、抓窗、真实日志、凭据、账号额度、推理、网络服务、全局测试、推送与发布。

## 验收
python -B -m unittest discover -s tests/TASK-117 -v 全部通过且无跳过。记录正反例、复现命令、来源、限制和接入方法。报告及交接不得包含私人数据。

## 进度
已交 20 场 140 局，6 项离线测试通过无跳过。8c8abb0 的 C# Simulation 逐场回放通过，13826 条事件、1498 个完整决策窗口。详见 reports/TASK-117/README.md 与 progress/handoffs/TASK-117.md。注释由 120 旁路生成，121 独立复验。
