# TASK-704 交接

- REVIEW，dev/task-704，qa-704，基线 ea379581af41c48423df183d0c337d5911b13caf。开发 SHA 用 git rev-parse dev/task-704。
- 仅 qa/TASK-704/samples.py、verify.py、reports/TASK-704/README.md、本卡及交接。无共享修改。冻结 demo-01、demo-06 双赛制各 6 例，完整重连跨三局四次，末局两次。旧建议与恢复后首条新触发分开标记。
- Windows x64 Python 3.13.9，加载 ../../scratch/activate.ps1 后运行 python -B qa/TASK-704/samples.py generate scratch/qa704-new，再用 check 替换 generate。生成须新目录。12 例 10306 行，30 内置反例、6 项外部反例符合预期，13 份生成文件一致。详见[报告](../../reports/TASK-704/README.md)及生成的 manifest.json。
- QA 子总控在 qa-704 先 git status -sb，按 management/orders/TASK-704.json 独立复核提交和样本。一级另验生产 Session、检查点、终局保存和失败恢复。仅样本自洽，不代表生产通过。冻结项不变，无其他路线复核要求，执行者提交后停工。
