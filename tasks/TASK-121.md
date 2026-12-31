# TASK-121 展示牌谱整体验收与 C# 回放对照

状态 REVIEW
优先级 P0
模块 replay
依赖 TASK-044 TASK-080 TASK-105 TASK-106 TASK-114
工作树 recordgate

## 归属与技术选型
第二十批 control，integration/control 负责验收。规划 recordgate。Windows x64、Python 3.13 标准库，合成测试与对照工具。121 可用独立 C# .NET 10 验收桥。生产实现继续由迁移线负责。先读 docs/18-demo-records.md 及对应已验收依赖。

## 目标
并行先开发验收器，独立实现 tests/TASK-121/gate.py --root <仓库根> 全库入口。按 docs/18-demo-records.md 检查20份、赛制主题、去重、牌数和分数、事件连续性、消费115/116/118/119/120证据。需离线实际调用 C# Simulation.ReadAsync 回放每场，在本树 scratch 用 git archive 固定提交导出 dotnet 和样本，建独立临时 .NET 控制台引用导出的 Replay 工程，不改生产文件，使用本机离线还原缓存。将可复现的测试桥源码留在 tests/TASK-121/。分开统计完整通过和部分覆盖，缺件必须明确未通过。单卡用合成样本测试。依赖未到时提交工具 REVIEW 交接，最终 DONE 须待 115–120 合入后由总控在集成树实跑全库。

## 写入范围
仅 tests/TASK-121/、reports/TASK-121/、本卡、progress/handoffs/TASK-121.md。scratch 仅本树临时使用。禁止改共享接口、src、dotnet、migration 或其他工作树。仅合成与模拟。禁止实机、抓窗、真实日志、凭据、账号额度、推理、网络服务、全局测试、推送与发布。

## 验收
python -B -m unittest discover -s tests/TASK-121 -v 全部通过且无跳过。记录正反例、复现命令、来源、限制和接入方法。报告及交接不得包含私人数据。

## 进度
ACTIVE c074fe9。工具与桥已交付，本卡 7 项通过。20 场自造夹具通过固定 090 回放，双负例拒绝。当前正式库缺件，门禁退出 1。待总控在 115–120 DONE 后逐场集成复验，详见 reports/TASK-121/README.md。
