# TASK-500 交接

- REVIEW，dev/task-500，D:/MahjongCodex/.worktrees/desktop500，基线 46efff3。
- 已按 management/orders/TASK-500.json 完成整场控制、播放条与逐巡复盘跳转。仅修改 IntegratedDemo 下 DemoController、MatchPlayback、PlaybackBar，另有本卡、交接、tests/TASK-500、reports/TASK-500。无公共依赖请求。
- 首先点加载 . D:/MahjongCodex/scratch/activate.ps1，执行 python -B scripts/manage.py check。构建、测试和启动详见 reports/TASK-500/README.md。20 场 1498 巡，21 次复盘请求与错误恢复通过，主窗启动关闭通过。
- 模拟候选为本树 scratch/checks/bin/Release/net10.0-windows/PlaybackChecks.exe，无参数进入原 WPF 主窗。运行器的最近场次仅存内存。生产装配和跨进程重开待一级集成。
- desktop 复验后需 visual 针对完整开发 SHA 进行 V3.1 对照。未截图或做视觉结论。实机、真实推理及冻结任务保持暂停。不要提交 scratch 或打包模拟启动器。提交后本执行会话停工待复核。

## 原卡整改

visual 8e91eda 退回 0a303a0 的 1120×760 半庄终局裁剪。原候选已留存于 scratch/candidate-0a303a0。PlaybackBar 依据当前内容和约束动态换行，新增 tests/TASK-500/LayoutChecks.cs，由 --check 同步执行。88 次 WPF 布局检查及原 20 场回归均通过，主窗正常启动关闭。新模拟候选沿用上方路径，三个哈希和旧版失败复现见报告末尾。待 desktop、visual 对新 SHA 独立重验，保持 REVIEW。
