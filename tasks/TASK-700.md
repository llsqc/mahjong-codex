# TASK-700 离线整场验收工具与故障回归

状态 DONE
优先级 P0
模块 replay
依赖 -
工作树 qa-700

## 归属
qa，integration/qa，由 QA 子总控独立验收工具。一级提供整合候选后另验实包。
## 委托与独立复核
management/orders/TASK-700.json，无 UI，无外线复核。遵守 docs/batch23.md，仅合成离线。禁止真实链路、查询、联网下载、全局测试、推送发布与再委托。
## 技术选型
- 开发批次：第23批
- 用途：测试与对照
- 开发语言：C#，可用 PowerShell 调度
- 运行环境：Windows x64 .NET 10，离线 feed，locked-mode，NuGetAudit=false
- 所属工程：tests/TASK-700/ 独立工具
- 复用与迁移：只读 228 的 demo-v1 和第23批 MatchBridge 契约，不复制生产实现，不改变发布依赖。
## 目标
显式指定候选目录，在独立临时副本验证 MatchComposition.Configure、MatchBridge 逐场推进、保存与最近场重开，输出可核对的逐场统计及失败退出码。
## 写入范围
仅 tests/TASK-700/、reports/TASK-700/、本卡和 progress/handoffs/TASK-700.md。临时产物在本树 scratch/ 或忽略目录。公共工程只读。
## 验收
按报告定向运行基线、自测、候选模式。冻结20场核对事件总数、逐巡位置与顺序、终局积分和持久化记录，异常覆盖损坏、缺失、提前中止或错误重开，缺少装配不得通过。候选未到则先以合成夹具覆盖工具正反路径，报告明确实包待验。记录命令和统计。
## 进度
独立工具与冻结基线已交付，20 场合成夹具和 11 项反例通过，旧版缺装配按预期拒绝。详见 reports/TASK-700/README.md。整合包待一级提供后由 QA 复验。
首轮退回已整改，增加逐次追加历史快照校验。正常夹具 20 场保留，overwrite 夹具第 2 场按预期失败。
QA 独立验收 79b59c401b3e443e4826033340f8d8fa73c6887d 通过，详见 management/reviews/qa/TASK-700/ 同名报告。暂合后重新离线构建，selftest、正常夹具均通过，覆盖历史在第二场退出 1。仅工具 DONE，最终整合包另验。
