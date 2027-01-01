# TASK-700 交接

- REVIEW，dev/task-700，qa-700，基线 c352816a8776e3343adeda58e5589640f32b7167。开发 SHA 由 git rev-parse dev/task-700 获取。
- 实现独立 C# 工具，固定基线逐巡序号，模拟故障，反射验收候选目录。仅 tests/TASK-700/、reports/TASK-700/、本卡及交接，未改共享接口。产物留本树 scratch。
- Windows x64 .NET 10，复测命令见 [报告](../../reports/TASK-700/README.md)。selftest 20 场、140 局、13826 事件、1498 决策，11 反例拒绝。无装配基线退出 1，QA 合成装配 20 场通过。
- 未验一级正式包、跨进程、视觉与实机。实机、日志、真实推理和账户额度继续暂停。
- qa 子总控按 management/orders/TASK-700.json 在 qa-700 先 git status -sb 并核对完整 SHA，独立复测后按流程验收工具。整合包到位后另跑 candidate 并记录来源与结果，勿把夹具算作产品证据。无其他路线复核要求。提交交接后执行者停工待复核。
- 首轮退回整改完成。每次保存校验旧文件相对路径和 SHA-256 保留且有新增，逐场 Load 仅检查最新记录。正向夹具历史 20 场通过，overwrite 第 2 场拒绝，重新提请 QA 复核。
