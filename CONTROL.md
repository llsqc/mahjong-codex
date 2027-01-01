# MahjongCodex 一级总控交接

> 读取 CONTROL.md，接任 MahjongCodex 一级总控。核实进度，汇报后等待安排。

## 当前交接快照

- 2027-01-02 01:54（本机 UTC+8），一级总控，integration/control 第30批。业务整合 6e12cd2，接收 features 00a5a9a，TASK-409、410 完成。用户仅授权核心功能二级组织两名三级。子会话已结束，两卡已解绑，派单关闭，冻结不变。登记 45 棵工作树，未清理旧树。
- 旧版第一次本人舍牌即取消，离线已复现。现在允许上一巡继续推理，下一次本人舍牌即失效。过期文字只供回看，详见[架构](docs/architecture.md)。同巡出现新的可选决策时以新决策为准。
- 已复核本页全文，保留下方历任传承要求。主仓 scratch/Batch30-TwoTurns-1/MahjongCodex.exe 通过 523 项文件校验。两卡合成树 25f296f 与整合版 dotnet、tools、tests、migration 相同。证据见[进度](progress/STATUS.md)。合入后核对 check、verify、diff --check。未替换正在运行的助手。
- 以本机 Git 引用为准，main 2005647 为 PR #6，origin/integration/control 指向 feedd16。本轮未联网刷新、推送或发布。请勿从旧引用恢复派单。同步前另核权限与当前分支差异。
- 下一步等用户结束当前对局，再按[待办](progress/NEXT.md)获得指定实机授权。未查当场日志和额度，未实发。真实服务并发、延迟与端到端结果未知。旧 TASK-219 链接测试曾受权限限制，本轮未复测。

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
