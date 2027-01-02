# TASK-413 交接

- REVIEW，dev/task-413，.worktrees/feat-413，基线 48f938bf011bd493747e7ec857307bd7a6617211。上级 features，management/orders/TASK-413.json。本卡至中期停工待审，原冻结项不变。
- App/Unified 下 PracticeTerms.cs、PracticeCopy.cs、PracticeDesk.cs 接入三词、简释、双巡和复盘。tools/Practice 下 PracticeNavigation.cs、PracticeWindow.cs 保留页面状态、键盘处理和诊断兼容。测试为 tests/Joint/Program.cs 和 Midpoint.cs。无共享接口请求。仅提交本卡改动。
- 进入上述树后先 git status -sb，按 AGENTS 核对，再按 reports/TASK-413/midpoint.md 的命令定向复测。使用本地 .NET 10.0.405 和 feed、Python 3.13。仅测离屏合成，未开窗。诊断 Status 保持旧格式，可见句式查 info.Text。展示层依赖既有 AnalysisNote 固定前缀与空格分隔，未来修改格式须同步核对。无新事实或推理。
- 仅本树 scratch/art 为构建，scratch/sdk、scratch/tmp、scratch/local.config 为隔离配置及缓存。scratch/joint-ac47df9eb72047f98d7e2b58d313ecae 为原版样例，scratch/joint-feb1e30c21e242b4b366f0eed894c3f1 和 scratch/joint-e8a5f84c8aa74ef9a3883cff4db552f0 为迭代，scratch/joint-5a5b3e1257494afda5abb8901cbf5460 为初版末次离屏，scratch/joint-321ec951c1a24d9e907fb70bc5d33f35 为整改离屏。未删除。两个既有便携版本 Action-1 和 TwoTurns-1 均未触碰。
- 待 features 复测及 visual、qa 跨线独立复核。后续需在获准环境核验真实布局、焦点和首显。请勿提前合入、签视觉通过或扩词。
- 原卡退回后在 1813ffa 上整改，当前有效摘要只写双方动作，上一巡和失效时转换已核验牌效并保留其他依据。常用术语改名。原命令复跑通过，新增五万试打 76 张与手切东 86 张隔离、过期回看及未知格式检查。仍待独立复验。
- 二次退回补齐 ClientPages 的试打和返回首选命令，PracticeDesk 传递单调时钟。tests/Joint/Midpoint.cs 从正式 PublishTimed 经 ButtonBase.OnClick 验证候选与返回，时钟缺失时不执行试打。仅本树 scratch/joint-f0c7eea177b4482d99436437450947bf 为联通迭代，scratch/joint-c60370ef7b0e415d83234a2c59fc39a1 为末次定向离屏。两构建均零警告零错误，--midpoint 通过。待跨线复验。
