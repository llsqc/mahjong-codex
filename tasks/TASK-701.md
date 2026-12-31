# TASK-701 验证中心合成会话独立验收工具

状态 DONE
优先级 P0
模块 replay
依赖 -
工作树 qa-701

## 归属
qa，integration/qa，QA 子总控独立复验。合成夹具先行，一级后续发起跨模块复核。
## 委托与独立复核
management/orders/TASK-701.json，单模块，无 UI，无其他复核路线。严格遵守 docs/batch23b.md，只验合成目录，不探测进程或窗口，不碰游戏、真实数据、网络、输入、推理、就绪标记、账户或额度，不发布推送或再派单。
## 技术选型
- 开发批次：第23批第二阶段
- 用途：测试与对照
- 开发语言：C#
- 运行环境：Windows x64 .NET 10，本地 feed，locked-mode，NuGetAudit=false
- 所属工程：tests/TASK-701/ 独立命令行
- 复用与迁移：只读 Domain/ValidationContracts.cs，不新增外部依赖，不改共享工程，不复用实机入口。
## 目标
显式输入一级合成会话目录，独立严格核验 recognition.jsonl 逐行 Sample、安全字段和值域、时间序号、关键帧和异常片段、统计及回放，输出脱敏汇总及非零失败码。结合已确认的 features 格式，未定字段明确待验，不猜测为已通过。
## 写入范围
仅 tests/TASK-701/、reports/TASK-701/、本卡、progress/handoffs/TASK-701.md。临时产物仅本树 scratch/，源目录只读。
## 验收
报告定向构建和运行命令、合成正反例和未验范围。至少核验正常合成回放、错序、越界、泄漏字段与值、损坏或缺件、统计不符和异常关联。拒绝链接和越界路径，错误不回显输入。仅据合成证据验工具，后续实际候选另验。
## 进度
独立验收器与可重建夹具已提交复核。10 帧正例及 23 项反例通过，路径与错误脱敏另测通过。详见 reports/TASK-701/README.md。一级候选及生产 Replay 待另验。
QA 验收 ff6bba8cd9eae0fa42df8f258891051d178f9da8 通过，见 management/reviews/qa/TASK-701/ff6bba8cd9eae0fa42df8f258891051d178f9da8.md。暂合重建后 23 项自测和 44 项独立反例均拒绝，一级指定五个合成会话复测均通过，86 份文件未变。仅工具 DONE，实机、图像来源和最终包未验。
