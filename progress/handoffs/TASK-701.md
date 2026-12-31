# TASK-701 交接

- REVIEW，dev/task-701，qa-701，基线 b16d6433c1725bcde24cfeb122f1ff086df4519d。开发 SHA 用 git rev-parse dev/task-701 获取。
- 合成会话只读验收工具与夹具，按 QA 转达的 401 格式和一级白名单独立回放。仅 tests/TASK-701/、reports/TASK-701/、本卡和交接，无共享接口修改，临时文件留本树 scratch。
- Windows x64 .NET 10 离线构建通过。10 帧正例、23 项反例、路径及输出脱敏另测通过。命令见[报告](../../reports/TASK-701/README.md)。
- 未验跨线候选、生产 Replay、真实来源、界面及实机。要求合成 Table 全供图，PNG 仅核结构与同帧一致性。32 MiB 提前淘汰情形另核。
- 由 QA 子总控按 management/orders/TASK-701.json 在 qa-701 先 git status -sb，再核对 SHA 及报告、复测后独立验收。无其他复核路线。仅本地，其他冻结项不变，执行者提交后停工待复核。
