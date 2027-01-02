# TASK-413 交接

- REVIEW，dev/task-413，.worktrees/feat-413，基线 48f938bf011bd493747e7ec857307bd7a6617211。上级 features，management/orders/TASK-413.json。本卡至中期停工待审，原冻结项不变。
- App/Unified 下 PracticeTerms.cs、PracticeCopy.cs、PracticeDesk.cs 接入三词、简释、双巡和复盘。tools/Practice 下 PracticeNavigation.cs、PracticeWindow.cs 保留页面状态、键盘处理和诊断兼容。测试为 tests/Joint/Program.cs 和 Midpoint.cs。无共享接口请求。仅提交本卡改动。
- 进入上述树后先 git status -sb，按 AGENTS 核对，再按 reports/TASK-413/midpoint.md 的命令定向复测。使用本地 .NET 10.0.405 和 feed、Python 3.13。仅测离屏合成，未开窗。诊断 Status 保持旧格式，可见句式查 info.Text。展示层依赖既有 AnalysisNote 固定前缀与空格分隔，未来修改格式须同步核对。无新事实或推理。
- 仅本树 scratch/art 为构建，scratch/sdk、scratch/tmp、scratch/local.config 为隔离配置及缓存。scratch/joint-ac47df9eb72047f98d7e2b58d313ecae 为原版样例，scratch/joint-feb1e30c21e242b4b366f0eed894c3f1 和 scratch/joint-e8a5f84c8aa74ef9a3883cff4db552f0 为迭代，scratch/joint-5a5b3e1257494afda5abb8901cbf5460 为末次离屏。未删除。两个既有便携版本 Action-1 和 TwoTurns-1 均未触碰。
- 待 features 复测及 visual、qa 跨线独立复核。后续需在获准环境核验真实布局、焦点和首显。请勿提前合入、签视觉通过或扩词。
