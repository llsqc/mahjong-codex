# MahjongCodex 一级总控交接

> 读取 CONTROL.md，接任 MahjongCodex 一级总控。核实进度，汇报后等待安排。

## 当前交接快照

- 2027-01-02 01:55（本机 UTC+8），一级，integration/control 第30批。已复核前任 43ac02f 交接。两卡 TASK-409、410 均 DONE，features 00a5a9a 已整合至 6e12cd2，停派，六卡冻结不变。等待用户安排。接任不继承分发、同步或实机授权。
- [PR #6](https://github.com/llsqc/mahjong-codex/pull/6) 已合入 2005647。本次后续 PR 同步两巡建议及停派记录。换机时在刷新远端后运行 git merge-base --is-ancestor 43ac02f origin/main，退出码 0 代表已含本批交接。用 git log -1 --oneline origin/main 查实际合并点。核对七条集成线同树，勿用旧派单窗口。
- 原机 45 棵工作树，接续时总控树干净。两张卡已解绑，新机默认 13 棵，保留已有开发树。原机 scratch/Batch30-TwoTurns-1 及本地设置不随 Git 迁移，按 [HOME.md](HOME.md) 恢复、[重建统一入口](docs/19-home-github.md#第30批本机复建)。不热替换运行中的程序。
- 原版 Akagi 先提示，Codex 最多保留上一巡推理至本人下次舍牌。旧结果仅回看，不恢复高亮。同巡新决策替换旧决策。已核对[进度](progress/STATUS.md)、[架构](docs/architecture.md)及本页传承要求。隔离副本与整合版生产、测试和打包源码一致。管理 check、verify、差异检查、20 场演示导出、.NET 10 统一构建、30 个合成场景、CheckJoint 模拟和 CheckUnified 复盘通过。
- [下一步](progress/NEXT.md)待当次授权。真实并发、延迟和整局效果未验。未查日志和额度，未实发，未做全量视觉回归或发布。旧 TASK-219 链接测试曾受权限限制，未复测。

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

用户重视单一入口、及时建议和简洁解释，避免扩项与重复实测。先显示 Akagi 参考以减少等待，联合模式由 Codex 判断，玩家自行操作。方案 A 默认不分发、不亲改业务，两者分别授权。

## 一级收工要求

每次结束、暂停、换机或交棒前在总控树替换顶部快照。只读核对也写时间、结论和停点，无变化明确说明。记录角色、批次、业务 SHA、主线及远端依据、在途和未提交工作、变更、验证命令与证据、未验风险、下一步和所需授权。不写凭据、真实日志、私人路径或会话标识。

业务变化更新进度及待办，入口变化核对恢复说明。运行 python -B scripts/manage.py check、python -B scripts/manage.py verify 和 git diff --check。仅提交本人改动，汇报分支、提交、验证、未同步项和停点。交接职责不扩大授权。用户禁写、权限不足、旧总控仍在写或冲突时保留现场，报告“交接未落盘”、原因与待补快照。中断后按 Git 差异补齐。
