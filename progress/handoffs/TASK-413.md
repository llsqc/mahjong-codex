# TASK-413 交接

- REVIEW，dev/task-413，.worktrees/feat-413，基线 48f938bf011bd493747e7ec857307bd7a6617211。上级 features，management/orders/TASK-413.json。本卡至中期停工待审，原冻结项不变。
- App/Unified 下 PracticeTerms.cs、PracticeCopy.cs、PracticeDesk.cs 接入三词、简释、双巡和复盘。tools/Practice 下 PracticeNavigation.cs、PracticeWindow.cs 保留页面状态、键盘处理和诊断兼容。测试为 tests/Joint/Program.cs 和 Midpoint.cs。无共享接口请求。仅提交本卡改动。
- 进入上述树后先 git status -sb，按 AGENTS 核对，再按 reports/TASK-413/midpoint.md 的命令定向复测。使用本地 .NET 10.0.405 和 feed、Python 3.13。仅测离屏合成，未开窗。诊断 Status 保持旧格式，可见句式查 info.Text。展示层依赖既有 AnalysisNote 固定前缀与空格分隔，未来修改格式须同步核对。无新事实或推理。
- 仅本树 scratch/art 为构建，scratch/sdk、scratch/tmp、scratch/local.config 为隔离配置及缓存。scratch/joint-ac47df9eb72047f98d7e2b58d313ecae 为原版样例，scratch/joint-feb1e30c21e242b4b366f0eed894c3f1 和 scratch/joint-e8a5f84c8aa74ef9a3883cff4db552f0 为迭代，scratch/joint-5a5b3e1257494afda5abb8901cbf5460 为初版末次离屏，scratch/joint-321ec951c1a24d9e907fb70bc5d33f35 为整改离屏。未删除。两个既有便携版本 Action-1 和 TwoTurns-1 均未触碰。
- 待 features 复测及 visual、qa 跨线独立复核。后续需在获准环境核验真实布局、焦点和首显。请勿提前合入、签视觉通过或扩词。
- 原卡退回后在 1813ffa 上整改，当前有效摘要只写双方动作，上一巡和失效时转换已核验牌效并保留其他依据。常用术语改名。原命令复跑通过，新增五万试打 76 张与手切东 86 张隔离、过期回看及未知格式检查。仍待独立复验。
- 二次退回补齐 ClientPages 的试打和返回首选命令，PracticeDesk 传递单调时钟。tests/Joint/Midpoint.cs 从正式 PublishTimed 经 ButtonBase.OnClick 验证候选与返回，时钟缺失时不执行试打。仅本树 scratch/joint-f0c7eea177b4482d99436437450947bf 为联通迭代，scratch/joint-c60370ef7b0e415d83234a2c59fc39a1 为末次定向离屏。两构建均零警告零错误，--midpoint 通过。待跨线复验。


## 第四阶段完整开发复交

- REVIEW，dev/task-413，.worktrees/feat-413。保留中期记录。046da90 的放行取代中期停点，委托见 245f329。起点 f863d43，范围 013a41d，完整实现 4eea45e，最后代码 ac0fb5e9c484a6d4aa712955140a75b956b2fa1f。原树未合入管理树。
- App/Unified 内新增 MahjongTerms 和 PracticeLibrary，更新 ClientPages、PracticeTerms、PracticeDesk、PracticeCopy、ReviewPages。tools/Practice 更新 PracticeNavigation 与 PracticeWindow。tests/Joint 更新 Program、Midpoint、WindowCheck，新增 LibraryChecks。正式窗口提供 MahjongCodex.TermText 资源。无共享工程或依赖变更。
- 回到任务根后先 git status -sb，再按 AGENTS 核验。详见 reports/TASK-413/full.md 的构建、测试和校对记录。--library、--midpoint、--window 均通过。自建合成窗口采用 168 DPI，未验实际输入法与 125%。首尾正文范围、空目录残留、无筋牌例、牌面间距及非超时分支均已修正。
- 原构建缓存继续使用，仅本卡树。最终样例分别为 scratch/joint-70931f2e98cd4104a611f7d3ee3340b6、scratch/joint-f2ede94fc84546ff8199956e3f2ec43d、scratch/joint-909d69abeb18492fa61ecec5f14ad492。以下列出其余本阶段合成迭代目录，全部保留，没有清理。
  - scratch/joint-0b52d0c1a28e4f98a905987efcb75f1a
  - scratch/joint-449558d31ef24ecbb225eb1b3471e948
  - scratch/joint-48e6cde2a38f4f7e89d447d32b8f2749
  - scratch/joint-a93ff0d1b2d4493494fbbde70df12494
  - scratch/joint-aadaf243fbfc415da818ad8f8b2fa781
  - scratch/joint-b343b9f3a6bb4902898e97913670724c
  - scratch/joint-bacbc02bc85b430086c027a521d1d3c7
  - scratch/joint-c687830cc80c44978541ed21983d7ad0
  - scratch/joint-c74e802a5b0c45b3aa9e5cc6a8fa9bd9
  - scratch/joint-c9649de744db451fa715e8ed14e0790d
  - scratch/joint-d14aae27e8644db2b99d6f1a756ab1f8
  - scratch/joint-daf339c5c93f4efabdd678e1847048d9
  - scratch/joint-eb25e3ee27cf439ea866468bc911f047
- 原有 Action-1、TwoTurns-1 均未触碰。仅上报候选，待 features、visual、qa 和一级按共同候选复核，勿提前合并。无未提交业务改动或新派单。

## 视觉退回 · 冷开与查询滚动

- 从 2b3680a 原卡继续，状态 REVIEW。只修改 PracticeLibrary 的目录滚动与首次焦点、tests/Joint 的探针和本卡记录。详见 reports/TASK-413/full.md 末节。实际窗口和离屏检查均通过，等待按新候选复核。
- 同一隔离构建目录。旧偏移复现 scratch/joint-07929d99d2114ec7bddb5fa74db24a92。两次迭代 scratch/joint-b29ba656f3e44b0682162ca600a61b7c、scratch/joint-8e8114c3a05c44ebbe23ae72093263b0。末次 --library-window、--window、--library、--midpoint 依次使用 scratch/joint-53b2ac647a5d4bd7a542d10dad5f4321、scratch/joint-17a99ea90a22433eaeb41d0f2de65db9、scratch/joint-121b95bad6ed4563b6a26ff534996117、scratch/joint-0afcb39556814599a9b5082328e933b1。均保留。未清理或合并。

## features 路线验收完成

- DONE，仅指 integration/features。开发提交 13ce902cf448e5c98326aae04c77eb40110ace59。三方 features、visual、qa 的同 SHA 决定与报告已核对，均为第二版 Batch31-Readability-2，联合树 ebf9e59498d618147e97873950e5b4c77dcfe026，ZIP SHA256 F1146616E10F444F5A16D666503F05A399A40E16F3F229CDEE98A3040E2F8CA0。管理 accept TASK-413 --sha 13ce902cf448e5c98326aae04c77eb40110ace59 成功。
- 本地 git merge --no-ff --no-commit 指向上述开发提交。仅任务卡进度段冲突，保留全部追加记录。合并工作树的业务、探针及报告与开发 SHA 相同。未引入其他路线代码。
- 在本树按 reports/TASK-413/full.md 的离线锁定参数构建 Release 日志版 App 和 CheckJoint，指定独立 --artifacts-path scratch/full413/merged，CandidateDir 指向该 App 构建输出。两工程零警告零错误。以该产物目录为工作目录，dotnet bin/CheckJoint/release/CheckJoint.dll 分别带 --library、--midpoint、--library-window、--window，4/4 通过。七类 49 词、单巡及跨巡回填、正式试打、复盘 45 → 45、冷开位置 20/20、两档复盘 95 → 95、原会话选择、出牌撤销与同批响应通过。冷开 1120×760 和 760×720 均为 168 DPI，偏移 0、返回按钮顶端 22.86 DIP。
- 保留本树 scratch/full413/merged/merge-*.txt 及 scratch/ 合成样例与定向截图，其中窗口证据在 scratch/joint-f60afd3acb734a2fb04cf4d9b8e762a4。bin、obj 为本轮构建缓存，未清理。Action-1、TwoTurns-1 未触碰。系统输入法、跨屏、真实推理、真实对局均未测。未推送或发布，后续总线整合由一级负责。
