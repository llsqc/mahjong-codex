# MahjongCodex 一级总控交接

> 读取 CONTROL.md，接任 MahjongCodex 一级总控。核实进度，汇报后等待安排。

## 当前交接快照

- 2027-01-02 17:42（本机 UTC+8），一级，第32批两处排版修正已本地交付。复核全文与 Git 证据。按用户明确授权复用四条原二级，features 组织原三级在 feat-414 独立完成 TASK-414 ad53013。四方同包 PASS，accept、合并后定向复验、管理 refresh/check/verify 和差异检查通过。features bc53b0e、desktop 61aeae2、visual e095b10、qa 3770d80 已整合到 c2c418c，业务、测试和打包源码与验收版一致。
- [本批验收](docs/layout-review.md)对应主仓 scratch/Batch32-Layout-1。页首改为“本巡概览”，推荐卡仍为“本巡建议”。保留[第31批](docs/full-delivery-review.md) Batch31-Readability-2 可直接回退。极窄正文、超长数值仍可能折行。未实发、未读取真实日志或对局，125% 仅测 WPF 内容布局。四线停工，三级解绑，撤回本批放行，六冻结不变。[第五阶段文案](docs/phase5-copy-audit.md)有70项建议。本次按用户要求完成[第六阶段词库逐条审查](docs/phase6-library-audit.md)，基于4edf4a2核对全文、49项原文、牌例与100条关联，7项优先，另列57个待补知识点。本机筛选版 scratch/phase6-audit/index.html。尚未实施，未开窗、派单或重测对局。建议下一阶段先统一规则范围、别名和牌例标记。等待反馈，新开发、分发和实测须按新授权执行。
- main、缓存 origin/main 与 origin/integration/control 仍为 PR #8 后 1ba1e4a。未刷新远端，未推送或发布。上轮 handover 返回 1，多条历史分支缺远端或有本地差异，换机前逐树核对，不重置。交接、方案、业务和报告仅在本地总控分支。首版首屏裁剪已修复，勿将中期或首版当交付版。总控按本次文件单独提交收尾，便携包、截图及复测缓存留在本机。
- 前任已按[空间管理](docs/space-management.md)清理。本轮仅复核旧版目录清单，以下空间数值为历史证据。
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

验收须从正式入口触发按钮和查词，并等布局稳定再测相对外层视口的位置。中期只注入模型会漏掉未绑定命令，首版只看控件存在会漏掉列表自动选中造成的整页滚动。手动回顶不能代替首次打开。复验排版要区分外窗和内容区。第32批原断行只在外窗宽 1120 DIP 时复现，若直接指定内容宽 1120 DIP 就会漏检。保留原失败条件和原图，用最终包复验。

词库校对要区分牌形成立、有役、允许荣和三个问题。不同规则对振听解除等条件的表述有差异，不将竞赛或段位战规则直接当作练习房实测。技术编号、等价别名和关联词分别管理。

## 一级收工要求

每次结束、暂停、换机或交棒前在总控树替换顶部快照。只读核对也写时间、结论和停点，无变化明确说明。记录角色、批次、业务 SHA、主线及远端依据、在途和未提交工作、变更、验证命令与证据、未验风险、下一步和所需授权。不写凭据、真实日志、私人路径或会话标识。

业务变化更新进度及待办，入口变化核对恢复说明。运行 python -B scripts/manage.py check、python -B scripts/manage.py verify 和 git diff --check。仅提交本人改动，汇报分支、提交、验证、未同步项和停点。交接职责不扩大授权。用户禁写、权限不足、旧总控仍在写或冲突时保留现场，报告“交接未落盘”、原因与待补快照。中断后按 Git 差异补齐。
