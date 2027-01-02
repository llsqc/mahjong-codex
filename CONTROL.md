# MahjongCodex 一级总控交接

> 读取 CONTROL.md，接任 MahjongCodex 一级总控。核实进度，汇报后等待安排。

## 当前交接快照

- 2027-01-03 03:56（本机 UTC+8），一级复核全文。用户授权本人直接将第36–41批合回原仓，保留历史，不分发。旧 main 为 6cbdde7，原有本地成果截至 7ffa315。项目级身份已核对。RC1 原始 ZIP 的 47 项、20 份演示、SDK 及 309 项标签源码复验一致。按 PR 检查、合并、原仓预发布、匿名下载校验、归档临时仓的顺序执行。以远端状态和后续记录核实结果，不继承操作授权。
- 以下为临时发行仓的历史记录。2027-01-03 03:29（本机 UTC+8），一级复核全文，按本次明确授权直接完成首发，无分发。[llsqc/MahjongCodex](https://github.com/llsqc/MahjongCodex) 已公开发布 [Lite v0.1.0-rc.1 预发布版](https://github.com/llsqc/MahjongCodex/releases/tag/v0.1.0-rc.1)。标签固定在独立匿名根 b6b5641，公开 main 92f421e 仅追加下载文档。GitHub 识别 Apache-2.0。匿名访问下载 ZIP 和摘要文件均与本地一致，未签名。 GitHub Release ID 507989506，公开接口核对 prerelease=true、draft=false，git ls-remote 核对标签及 main。原 llsqc/mahjong-codex 和内部远端配置未改，内部未同步项同下。本次推送和发布授权已结束。未新增实测，等待安排。
- 第41批发布前记录，[第41批](docs/batch41.md) TASK-711 本地验收通过。复用 QA 与原三级，内部源码 36de4b9、材料 097713d、QA edcd0a9、整合 88a3f25。三级已停工解绑，收回派单，六冻结不变。本轮分发与离线启动查词授权结束。main 与上次确认的 GitHub 仍为 [PR #9](https://github.com/llsqc/mahjong-codex/pull/9) 6cbdde7，未刷新远端。总控、QA 和 dev/task-706 至 711 未同步。未推送、开 PR、打标签或发布。
- [一级验收](management/reviews/control/TASK-711/097713d17b33eb7770970c4d7b70c99c8f07d019.md)与[本地发行草稿](reports/TASK-711/RELEASE-DRAFT.md)。本次实际发布 ZIP 与留存源码只认总控树 scratch/p41/dist/MahjongCodex-Lite-v0.1.0-rc.1-local3-20270103-031129-5b8d4ba406.zip 与 scratch/MahjongCodex-v0.1.0-rc.1-Lite-source.bundle。独立匿名根 b6b5641，309 项源码，离线复建两次包内 47 项一致。隔离启动查词、退出及系统运行时来源已验。旧 TASK-708 禁外链，与新增官方运行时入口冲突，按本批引用检查复验。项目未签名。未验净机、Lite 完整练习回退、真实对局或推理。管理 check、verify 和差异检查通过。等待用户安排。
- 第40批 [TASK-710](management/reviews/control/TASK-710/1efc61275e9fa3361b44f0ae8c14c4b819e9bc60.md) 内部源码 e1a1b9c、材料 1efc612、QA e8db5ff、整合 a0650ad。匿名根 8d35cbe 对应 scratch/p40/dist/ 旧便携包和 scratch/MahjongCodex-v0.1.0-rc.1-source.bundle 保留回退，摘要已核，不沿用 Lite 的分发结论。
- 第39批 [TASK-709](docs/batch39.md) 核验 80fdbca、QA 44ba81f、整合 b12b2ef。[当时的一级验收](management/reviews/control/TASK-709/80fdbca3b0eeb5181f8f7e7466f15d6d6b7ef2d7.md)记录原工程 553544e 旧包，限内部回退。合成日志练习、复盘与第37批隔离切换已验。其来源、版本和摘要不代表第40批。
- 第38批 [TASK-708](docs/batch38.md) 开发 9b26497，QA 2a2842f、整合 7830964。[项目首页](README.md)、[使用指南](docs/usage.md)、贡献指南、变更记录及 Issue / PR 模板见[一级审核](management/reviews/control/TASK-708/9b26497f5aea33b3d2dc2c63fd2cc68e67e645ab.md)。只读复用第35批合成复盘图。按已提交文件核对链接、控件与隐私说明。未验线上渲染。
- 第37批 [TASK-707](docs/batch37.md) 开发 cca722e、QA 8804505、整合 e87324d。[一级复核](management/reviews/control/TASK-707/cca722ecf8f1346cc97635e43573a7c26547e6ba.md)记录离线复建及摘要。总控树 scratch/p37/dist 以 MahjongCodex-20270103-020307-5cc9614722.zip 为第37批候选，526 项，统一包去掉旧 RC3 脚本和摘要。仅对有权许可的自有部分使用 Apache-2.0。按[发行规范](RELEASE.md)先确认贡献及第三方权利、微软分发条件和独立验收。第39批已在隔离副本验证回退。
- 第36批 [TASK-706](docs/batch36.md) 开发 b984218、QA 4d5f1e9、整合 b6bf6ea。[构建指南](migration/package/Build.md)及[一级复核](management/reviews/control/TASK-706/b9842189d9ea024be64d1c3838df482721e2dee6.md)。克隆主线后检出本地提交，3a88dcd 默认在线空缓存通过，最终 SHA 离线复建两轮，旧版 524 个文件逐一相同。历史候选在总控树 scratch/phase36 clean/dist。系统 PowerShell 须明确加载校验模块，运行时 createdump.exe 不计入用户入口。
- 当前只对本人四人 AI 练习设计，其他三家起手和摸牌投影为未知。未验证真人桌兼容性或平台许可，不以可解析推断可用于真人实时辅助。第35批[TASK-417](reports/TASK-417/README.md)已本地交付主仓 scratch/Batch35-ReviewTitle-1。1120宽复盘标题末尾“不同”孤行已解决。原文、字号与统计不变。上版[第34批](docs/copy-final-review.md) Batch34-Copy-Final-3 保留回退。70项文案和74词复审已结项，不续扩。
- 复用原 features、visual、qa 与原三级。开发 e15bd2d，features e2c3bbc、visual ca20bd7、qa 7af9168 已整合至 21c939e，业务及定向测试与验收来源一致。总控独立解压运行 EXE，使用合成记录打开逐巡复盘，定向截图见总控树 scratch/title-e15bd2d15e/client.png、outer.png。交付包 CheckJoint --layout 20组通过，175%原窗、125%离屏。未测跨屏，未实发、未读真实日志或对局。管理 refresh/check/verify 及差异检查通过。
- 本机主仓 scratch/archives/INDEX.md 按任务定位已回收现场。27 条分支均为 6cbdde7 的祖先，tasks-6cbdde7.bundle 已在隔离仓库恢复 27 个原始 SHA 并通过 fsck。各任务 ZIP 与清单逐项回读匹配 11,045 份文件（含 467 张 PNG），两处测试连接仅记关系，未跟随。SHA256SUMS.txt 自身 SHA-256 为 f6846a38c4aa6ae5830dc7f17a8a17b225ad0074bcf1a85a0e73b3361a670196。仅本机保存，换机须单独安排，不能从 GitHub 恢复忽略文件。
- [总表](tasks/INDEX.md)184张 DONE，另5张 BLOCKED、12张 WAIT、1张 READY，六冻结包含099。按[迁移衔接](docs/migration/README.md#旧任务衔接)区分历史验收、Steam补缺与可选扩展。建议优先确认当前网页日志版完整练习和联合分析证据。真实验证需另获授权，不启动封存的070。 [段位场数据调查](https://github.com/shinkuan/Akagi/blob/v3.10.0/src/bridge/majsoul/mod.rs#L2050-L2129)发现 game_meta 不随标准 MJAI 开局事件序列化，当前无法可靠辨别房型，未验证段位场适配。
- 上批工作树与本地分支从各 40 降至 13，现增加 qa-706 至 qa-711，共各 19，保留主仓、总控、六路线及五棵冻结树。仅计上批 27 树普通文件 649,492,608 字节，替换为归档 215,649,507 字节。同期卷可用增加约 526 MiB，会受其他进程影响。705 临时样本在原环境核验 114 份后回收，未改权限，目标树无未核验项。双版本总清单和运行时复验通过。[集中归档与回收](docs/space-management.md#三级任务集中归档与回收)已纳入长期规范，清理和远端操作须分别核实当次授权。以下为更早批次的历史证据。
- 主仓 scratch 的 Batch30-Action-1 与 Batch30-TwoTurns-1 各 523 项清单通过。保留 Akagi、模型、历史对局、配置、截图、扩展和开发工具。51 份旧包或验证目录的重复 runtime 已移除，旧包重新运行需按清单补回。仅清理已核验的临时副本、压缩包和编译缓存。3 套独立旧 PR 恢复验证克隆已回收，不含主仓登记树。
- 可测目录按同一范围逻辑大小从 18.88 降至 5.23 GiB（含内嵌引擎）。另排除内嵌引擎后逻辑约 5.00 GiB，硬链接去重与标准 NTFS 压缩后估算约 4.00 GiB。D 盘可用空间增加约 14.58 GiB。21 个访问受限的临时目录未统计，跳过 4 个链接，未修改权限。不能保证全量达标。
- 1709 个工具和缓存文件压缩前后哈希相同，.NET 10.0.405、Rust 1.101.0、Python 3.13.9 和 3.13.17 版本检查通过。按[待办](progress/NEXT.md)等待用户安排，未经新授权不继续清理。

## 新会话先做什么

1. 先读[长期规则](AGENTS.md)。主仓 main 进入时优先核对 .worktrees/control/CONTROL.md。只允许一台机器、一个一级写入。确认旧总控停工和在途改动归属前只读，不接管绑定。缺环境或换机看 [HOME.md](HOME.md)，获准后才恢复。若 python 不在 PATH，本机可从总控树使用 ../../scratch/tools/python/python.exe（3.13.9）执行管理命令。Git 不迁移旧聊天、私有数据或一次性授权。
2. 在 .worktrees/control 核对 integration/control。先读[治理](docs/14-governance.md)、[管理](management/README.md)，再核对[进度](progress/STATUS.md)、[待办](progress/NEXT.md)、[流程](docs/05-workflow.md)、[集成](docs/15-integration.md)和[验收](docs/16-acceptance.md)。

~~~powershell
git status -sb
git branch --show-current
git worktree list
python -B scripts/manage.py check
python -B scripts/manage.py board --all
python -B scripts/manage.py sessions
python -B scripts/manage.py handover
git log --oneline origin/integration/control..HEAD
git diff --stat main...HEAD
~~~

3. 逐树核对脏树、分叉、历史分支和本地独有提交。按 Git、源码及验收证据纠偏，说明远端是否刷新。报告 handover 异常，不重置或清理。
4. 中文简报目标、版本、完成与未验、在途和未同步项、风险及建议顺序，然后等待。接任不授权开发、分发、绑定、定时器、实测、推理或远端操作。

## 按需查阅

让玩家知道打什么、为什么、有何风险。查[架构](docs/architecture.md)、[决策](docs/decisions.md)或[任务索引](tasks/INDEX.md)。

## 历任一级总控的持续传承责任

**每一任必须接续前任的项目记忆，为下一任完善本页，并要求下一任向再下一任传递同一责任。** 义务随岗位生效，一次性授权不继承。

1. 接任时对照 Git 和验收证据补缺纠错，存疑处标明待核实。
2. 任期内及时记录长期偏好与规则、重要决策的背景和理由、问题成因与有效做法。临时安排仅写快照。
3. 离任前复核全文，去重并淘汰过期指引。本页保留关键结论，细节链接至进度、决策和报告。
4. 交棒前确认下一任无需旧聊天就能说明目标、取舍、已验与未验、风险、优先级、授权边界及自身传承责任。快照写明复核结论或缺口，仅刷新时间不足以交棒。

文案保留专业日麻术语，分析要用完整句讲清对象、依据和取舍，避免两三个字的碎句。用户已选知识库入口方案 A，保留三页导航，未连接的对局助手和逐巡复盘可浏览全库，实战原位查词。入口选择不授权分发。用户重视单一入口、及时建议和简洁解释，避免扩项与重复实测。先显示 Akagi 参考以减少等待，联合模式由 Codex 判断，玩家自行操作。只要同一决策有效就保留建议，出牌后仍给上一巡一次回填机会。预热就绪要验证两条通道都完成，不能仅看界面状态。方案 A 默认不分发、不亲改业务，两者分别授权。

用户要求以改善现有文字为终点，不能把增加知识点当作完成语言优化的前提。原7.4后段98或106词的规划已取消。复审时把当前建议、失效回看、上一巡和词条放在一起比对。无法确认房规就只写眼下可确定的影响。筛选为空时只给能恢复结果的操作，按真实控件执行验证。

验收须从正式入口触发按钮和查词，并等布局稳定再测相对外层视口的位置。中期只注入模型会漏掉未绑定命令，首版只看控件存在会漏掉列表自动选中造成的整页滚动。手动回顶不能代替首次打开。复验排版要区分外窗和内容区。第32批原断行只在外窗宽 1120 DIP 时复现，若直接指定内容宽 1120 DIP 就会漏检。保留原失败条件和原图，用最终包复验。

词库校对要区分牌形成立、有役、允许荣和三个问题。不同规则对振听解除等条件的表述有差异，不将竞赛或段位战规则直接当作练习房实测。技术编号、等价别名和关联词分别管理。关联验收要逐批从默认“现物”遍历。原有100条关联目标全部有效，但只可到达26项，单查断链会漏掉孤立词组。

校对推荐理由时，同一张舍牌也要核对巡目、可见牌和候选身份。统计差额不足以推出局部牌形或模型动机。首屏给一条影响选择的差别，展开才补已核实的依据。

用户指出立直原稿花篇幅讲宣言牌被荣和，却没说立直的价值。词条先解释概念、作用，再用具体牌例说明收益与代价。影响眼下选择的限制留在正文，少见例外按需展开，规则出处单列。不要把校对笔记写给玩家。

旧词库已支持宽窄布局、原位简释、收藏和逐级返回。设计对照应保留已验证的能力。区分牌面、动作与牌的来源，避免让玩家凭单个金框猜牌义。用户关注新版能否直接从EXE使用。离线设计稿与便携包分开说明，验收须从交付程序进入。按路径划分工作，App/Unified页面装配归features，Desktop复用控件归desktop。

知识库有内层目录和外层页面两处滚动。首开、清除和返回后都要核对选中行上下边界是否同时落在两层可见区。多线同时跑 WPF 测试会争抢焦点。按次序独占窗口，区分等待锁超时和界面断言失败。系统自动化只枚举到页签时，应在隔离解压的 EXE 里实际点开入口和词条，定向取图。标题换行既要检查数字和单位，也要看完整短语是否被拆散。用一位数和多位数复测，宽窗不应无故换行。

开源准备以用户能理解、实际够用为准。便携版与开发工程、构建缓存、历史归档分开。按实际产物核对第三方条款，不能从代码许可证推定模型权重或训练数据可以再分发。用独立保存的可信摘要验包，相邻摘要与包内清单只能验证一致性。外部程序名按完整文件名判断，不能用后缀误判主程序。

项目首页优先服务第一次接触本项目的玩家，维护和换机指引保留独立入口。涉及操作顺序时核对实际调用路径，尤其手选日志会直接进入确认。公开截图只用核实来源的合成示例，核对画面和元数据。

验收时固定源码提交和主包摘要，独立复建按去除顶层目录后的文件集合逐件比对。只在解压副本开窗，切回旧版后再回到新包核对记录哈希。切勿用测试过的目录制作发行包。复用三级时核对宿主线程标识，不能只看显示名或文字报告。

用户选择 [llsqc/mahjong-codex](https://github.com/llsqc/mahjong-codex) 统一开发、PR 和发行，保留历史签名及管理证据，不重写既有身份。所有新提交用 llsqc 和该账号的 GitHub noreply 地址，使用项目级配置，换机后核对作者及提交者，禁止回退到私人邮箱。临时仓 llsqc/MahjongCodex 仅作首发存档，勿继续开发或覆盖旧附件。RC1 标签保留独立源码根以匹配文件版本，后续版本从经核验的原仓提交构建。自有代码、文档及合成截图使用 Apache-2.0，版权署名 MahjongCodex contributors。首选完整 Lite ZIP，用户另装 Windows x64 .NET 10 桌面运行时。保留 apphost 的 MIT 原文和上游声明，新增依赖或换包须重核。换机另备份未跟踪的 bundle、摘要、ZIP 和证据。

## 一级收工要求

每次结束、暂停、换机或交棒前在总控树替换顶部快照。只读核对也写时间、结论和停点，无变化明确说明。记录角色、批次、业务 SHA、主线及远端依据、在途和未提交工作、变更、验证命令与证据、未验风险、下一步和所需授权。不写凭据、真实日志、私人路径或会话标识。

业务变化更新进度及待办，入口变化核对恢复说明。运行 python -B scripts/manage.py check、python -B scripts/manage.py verify 和 git diff --check。仅提交本人改动，汇报分支、提交、验证、未同步项和停点。交接职责不扩大授权。用户禁写、权限不足、旧总控仍在写或冲突时保留现场，报告“交接未落盘”、原因与待补快照。中断后按 Git 差异补齐。
