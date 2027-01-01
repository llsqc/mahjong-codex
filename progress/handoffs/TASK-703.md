# TASK-703 交接

- REVIEW，dev/task-703，qa-703，基线 b08c296e65ad2e093eb6e7dca103c7eede60742d。开发 SHA 用 git rev-parse dev/task-703。
- qa/TASK-703/samples.py 生成，verify.py 自洽回归。只改上述两文件、reports/TASK-703/README.md、本卡及交接，无共享变更。生成物留本树 scratch。
- Windows x64，Python 3.13.9。点加载 D:/MahjongCodex/scratch/activate.ps1 后，python -B qa/TASK-703/samples.py generate scratch/qa703-review，再用 check 替代 generate。生成须用新目录。30 例 414 行，56 个建议、58 个检查点、54 个反例均符合预期，两份输出逐字节相同。
- 详见[报告](../../reports/TASK-703/README.md)及生成的 manifest.json。无明确玩家选择的过及九种九牌不追认，旧投影会丢弃流局 reason。一级须在独立 scratch/logs/<case>/inspector.jsonl 先绑定空文件再追加，样本不直接作为 Session 路径。
- qa 子总控在 qa-703 先 git status -sb，按 management/orders/TASK-703.json 核对提交和定向复验。无外线复核，生产 Session 和真实来源均未验，一级后续整合。冻结项维持，执行者交接后停工待复核。
