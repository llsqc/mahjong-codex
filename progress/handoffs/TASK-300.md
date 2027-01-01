# TASK-300 交接

- REVIEW，dev/task-300，vis-compare，基线 d31d238107411a04837a4b1fb46e0263e00adff2。
- 完成 tests/TASK-300/Pair.ps1、Test.ps1、[自测报告及复验清单](../../reports/TASK-300/README.md)、本卡与交接。无公共接口变更，无其他待提交文件。合成图保存在忽略的 scratch。
- Windows x64 PowerShell 7.7。进入 .worktrees/vis-compare，先 git status -sb，再 pwsh -NoProfile -File tests/TASK-300/Test.ps1。8×3、24 点、5 项拒绝与输入哈希检查通过。
- visual 路线，management/orders/TASK-300.json。提交后执行者停工，交 visual 子总控复测工具与清单。仅合入本卡范围。
- 未启窗或截图，未实测 DPI 或 TASK-500。实际视觉复验由子总控等完整候选另验。实机、真实日志、推理、额度及冻结任务均未涉及。
