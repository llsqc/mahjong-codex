# TASK-050 手动输入离线体验版

状态 DONE
优先级 P0
模块 decision
依赖 TASK-017 TASK-018 TASK-020 TASK-042 TASK-045 TASK-047
工作树 manual

## 目标
实现中文控制台体验版，支持交互和参数输入手牌与摸牌，区分赤五，选择东风战或半庄战。用已有本地算法给出合法舍牌及可验证的牌效理由；缺失信息明确降级。 先读 [模块设计](../modules/decision.md) 和 [体验版接口](../contracts/preview-v1.md)。

## 写入范围
src/manual/ 及 tests/TASK-050/、reports/TASK-050/、本卡和 progress/handoffs/TASK-050.md。其他路径修改请求交总控。

## 验收
覆盖样例、手输、非法张数、超四张、重复输入、退出和 UTF-8。结果明确标识本地算法，禁止冒充 Codex 或 Akagi。按第九批接口提供 main。 仅离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第九批独立工作树 .worktrees/manual，不依赖同批未合入的代码。
一并提供交互、参数、样例及 UTF-8 入口。9 项离线测试通过，详见[报告](../reports/TASK-050/README.md)和[交接](../progress/handoffs/TASK-050.md)。

总控离线验收通过。9 项通过，门清无杠未立直普通摸牌的本地舍牌练习。
