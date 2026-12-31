# TASK-012 公共牌桌识别

状态 BLOCKED
优先级 P0
模块 vision
依赖 TASK-010
工作树 table

## 目标
识别四家牌河、立直、副露、宝牌和拔走的牌。先读 [模块设计](../modules/vision.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/vision/table/ 及 tests/TASK-012/、reports/TASK-012/、本卡和 progress/handoffs/TASK-012.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
横置、鸣牌、加杠、末行换行和遮挡测试，避免重复计牌。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第五批 .worktrees/table。仅使用共享数据包与自建合成输入。处理四向旋转、横置立直牌、鸣牌来源和副露去重、宝牌与遮挡。不得自行抓窗或另建真实标定。 按 docs/10-steam-calibration.md 共享标定。

已接入 010 Scan 和领域 Observation，11 项合成与 9 项上游回归通过。共享 current.json 未发布，真实模板、校准与独立留出验证待补。见 [报告](../reports/TASK-012/README.md) 和 [交接](../progress/handoffs/TASK-012.md)。

第十四批从 4aa4e96 恢复，补充同版锁定、区域可用性与脱敏诊断，TASK-012 合成 22/22 通过。011 本轮审核中断未发布，九区真实校准与独立留出仍阻塞。

第十四批离线补充，九区逐帧诊断和严格判空已完成。TASK-012 合成 26/26 通过，真实验收维持 BLOCKED。
