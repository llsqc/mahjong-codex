# MahjongCodex 一级总控交接

> 读取 CONTROL.md，接任 MahjongCodex 一级总控。核实进度，汇报后等待安排。

## 当前交接快照

- 2027-01-02 02:53（本机 UTC+8），一级，integration/control 第30批。复核 cfc2ca9 与本页全文。仅核对选定目录文件大小，Action-1 约 174 MiB，其中 runtime 约 171 MiB。非全盘统计，未清理、未刷新远端，业务与停点不变。TASK-411、412 已完成，用户反馈本机试用暂未发现问题。停派，六卡冻结不变。后续工作需当次授权。
- [PR #8](https://github.com/llsqc/mahjong-codex/pull/8) 已按保护规则合并，main、origin/main、origin/integration/control 和本机七条集成线快进到 1ba1e4a，树内容同 82bd038。本次收工记录另存本地 control，未再推送。远端其他路线仍为此前快照，勿据此重启派单。
- 本机三轮清理后 38 棵工作树。仅移除已合入并无独有资料的 229、230、301、401、404、405、407、602、603 工作树，保留任务分支。旧包有存档、检查点、配置或扩展依赖，以及有独有数据或嵌套树的验证副本均保留。不得据此推定下一次获准清理。
- 主仓 scratch 下 Batch30-Action-1 和 Batch30-TwoTurns-1 各 523 项通过清单核验。保留 Akagi 和开发环境，本地包不随 Git 迁移。日志练习按操作保留建议，双通道预热完才报告就绪。参见[进度](progress/STATUS.md)、[待办](progress/NEXT.md)和[恢复入口](HOME.md)。本次检查管理 check、verify 与差异，不重测实局、不追加推理。无整局逐次指标，未验全量视觉和旧 TASK-219 链接测试。

## 新会话先做什么

1. 先读[长期规则](AGENTS.md)。主仓 main 进入时优先核对 .worktrees/control/CONTROL.md。只允许一台机器、一个一级写入。确认旧总控停工和在途改动归属前只读，不接管绑定。缺环境或换机看 [HOME.md](HOME.md)，获准后才恢复。Git 不迁移旧聊天、私有数据或一次性授权。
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

用户重视单一入口、及时建议和简洁解释，避免扩项与重复实测。先显示 Akagi 参考以减少等待，联合模式由 Codex 判断，玩家自行操作。只要同一决策有效就保留建议，出牌后仍给上一巡一次回填机会。预热就绪要验证两条通道都完成，不能仅看界面状态。方案 A 默认不分发、不亲改业务，两者分别授权。

## 一级收工要求

每次结束、暂停、换机或交棒前在总控树替换顶部快照。只读核对也写时间、结论和停点，无变化明确说明。记录角色、批次、业务 SHA、主线及远端依据、在途和未提交工作、变更、验证命令与证据、未验风险、下一步和所需授权。不写凭据、真实日志、私人路径或会话标识。

业务变化更新进度及待办，入口变化核对恢复说明。运行 python -B scripts/manage.py check、python -B scripts/manage.py verify 和 git diff --check。仅提交本人改动，汇报分支、提交、验证、未同步项和停点。交接职责不扩大授权。用户禁写、权限不足、旧总控仍在写或冲突时保留现场，报告“交接未落盘”、原因与待补快照。中断后按 Git 差异补齐。
