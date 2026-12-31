# TASK-500 交接

- REVIEW，dev/task-500，D:/MahjongCodex/.worktrees/desktop500，基线 46efff3。
- 已按 management/orders/TASK-500.json 完成整场控制、播放条与逐巡复盘跳转。仅修改 IntegratedDemo 下 DemoController、MatchPlayback、PlaybackBar，另有本卡、交接、tests/TASK-500、reports/TASK-500。无公共依赖请求。
- 首先点加载 . D:/MahjongCodex/scratch/activate.ps1，执行 python -B scripts/manage.py check。构建、测试和启动详见 reports/TASK-500/README.md。20 场 1498 巡，21 次复盘请求与错误恢复通过，主窗启动关闭通过。
- 模拟候选为本树 scratch/checks/bin/Release/net10.0-windows/PlaybackChecks.exe，无参数进入原 WPF 主窗。运行器的最近场次仅存内存。生产装配和跨进程重开待一级集成。
- desktop 复验后需 visual 针对完整开发 SHA 进行 V3.1 对照。未截图或做视觉结论。实机、真实推理及冻结任务保持暂停。不要提交 scratch 或打包模拟启动器。提交后本执行会话停工待复核。
