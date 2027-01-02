# TASK-707 交接

- dev/task-707，qa-707。基线 5a145a5，最终构建输入 bec48a4c087b050923c5eda9a2d9691ea0808027。交付头以 git rev-parse dev/task-707 为准，停在 REVIEW。
- 仅许可、隐私、发行文档及统一日志版打包校验与定向测试。历史构建路径保留，产品和管理程序未改。目录与 ZIP 各 526 件。复核应在同提交的干净 LF 检出中用 Verify.ps1 -Folder -Extract -TrustedZipHash 指定独立保存的可信 ZIP 摘要。
- [定向报告](../../reports/TASK-707/README.md) 列明冷、热构建、10 个探针场景、失败与恢复、包哈希和未验范围。本树 scratch 保留约 2.73 GiB，本地候选未发布。权利与条款执行仍待公开前核实。
- 请 QA 审计交付头并独立复测，再交 control 复核。未授权开窗、真实使用、推送发布或清理。
