# 会话、委托与复核操作手册

日常在 .worktrees/control 执行以下只读命令。最后一项按本地 origin 跟踪引用检查所有树，存在本地独有提交时会返回非零。换机前按[同步规则](../docs/15-integration.md)另行刷新引用。

~~~powershell
python -B scripts/manage.py check
python -B scripts/manage.py board --all
python -B scripts/manage.py sessions
python -B scripts/manage.py ready --scope csharp
python -B scripts/manage.py handover
~~~

## 派单前先核对方案 A

先按[三级管理规范](../docs/14-governance.md)核实本次授权。默认只查状态、分析和设计。明确指定一级亲改时不建下级会话、不派卡。用户明确授权分发时，一级只联系必要二级，按需复用，不直接向三级派单。

`permissions.json` 的 delegation 记录长期授权边界，角色列表约束管理命令。只有二级具有 assign 和 open 权限。脚本不能读取用户对话，宿主和父级必须在创建、唤醒、发消息或派单前核实本次授权。dispatch、冻结表、委托与分支校验仍须全部通过。以下命令示例不构成授权。

## 空间交接

验收与换机前按[本机空间管理](../docs/space-management.md)核对空间预算、可用双版本和待回收目录。管理检查通过不代表可删除。完成批次按[集中归档与回收](../docs/space-management.md#三级任务集中归档与回收)建立主仓 scratch/archives/ 本地索引，先验证资料与 Git 备份可恢复，再按授权逐项回收。scripts/integrate.py 的 archive 命令仅覆盖单树 Git 备份和移除，不能代替独有资料归档、分支删除授权及完整性复核。

## 本机绑定

逻辑标识为 control、路线名、TASK-NNN。对应树的分支头是最新已提交进度，卡和交接保留任务上下文。available 只表示管理树存在。bound 只表示有本机登记，stale 表示逻辑岗位已消失。不得据此推断聊天在线或授权。

仅一级在 control 执行 `bind <标识> --session <本机代号>` 和 `unbind <标识> --session <原代号>`。先绑定一级，再绑定二级和已派单的三级，解除时倒序执行。一个代号只绑定一个岗位。使用可定位到本机会话的唯一代号，不含凭据、私人路径或对话内容。主仓 scratch/session-bindings.json 不入 Git。遇到重复、遗留临时文件或旧绑定时先核对实际会话，确认旧执行者停止。禁止自动接管。会话创建、消息和暂停由人或获授权的宿主工具执行。

## 路线委托

以下仅为格式示例，不是任务。二级在自己集成树中建立 management/orders/TASK-NNN.json，并与卡一起提交。每条未完成委托预留所列路径。文件写全名，目录结尾加 /。共用目录按文件拆分。未列路径只读。任务卡、对应交接、tests/TASK-NNN/ 与 reports/TASK-NNN/ 默认允许，无需重复列出。纯报告卡可填空 paths。

~~~json
{
  "route": "desktop",
  "goal": "填写总控批准的可验证目标和不做范围",
  "paths": ["dotnet/src/App/UI/Example.xaml"],
  "ui": true,
  "reviews": ["visual", "qa"]
}
~~~

任何可见变更设置 ui 为 true，必须包含 visual。交付、稳定性或跨模块改动按批准计划列入 qa。复核方必须不同于实施路线。只按已启用路线派单。委托不能扩大 scopes.json 规定的所有权。每次改范围均重新核对并提交。角色变动或规则变化先暂停相关委托。

## 验收记录

开发者在 reports/TASK-NNN/ 放报告，更新本卡与 progress/handoffs/TASK-NNN.md，提交后向所属二级给出完整开发 SHA。先核对开发树干净和交接，再按下列顺序执行。

1. 路线负责人把核对过的交接同步到路线树，执行 sync，提交更新后的卡和看板。执行 `audit TASK-NNN` 取得开发 SHA，检查路径、元数据和证据。
2. 所属路线及 reviews 中每条独立路线分别复核这个 SHA。在各自 integration/<审核路线> 提交 management/reviews/<审核路线>/TASK-NNN/<完整SHA>.md 和同名 .json。报告写明命令、通过数、失败和未测项。视觉报告另列参考版本、候选包哈希、窗口尺寸、DPI、差异及本地截图位置。截图和程序不入库。
3. 所有审核者按下列格式填写。拒绝时 result 写 FAIL，按原任务退回。每次提交变更都以新 SHA 重验，禁止沿用旧报告。
4. 所属路线执行 `accept TASK-NNN --sha <完整SHA>`。它只核验当前分支、开发树、已提交的复核决定及报告，不合并、不写 DONE。人须检查报告真实性和命令结果。跨线复核决定需在本机有对应分支。未登记自动套件的路线按[人工集成流程](../docs/15-integration.md)复验候选。自动集成仍限既有登记套件和一级权限。

~~~json
{
  "task": "TASK-NNN",
  "sha": "<完整开发SHA>",
  "reviewer": "visual",
  "result": "PASS",
  "checks": "填写实际复验项目、命令和结果",
  "untested": "填写未验项或无",
  "report": "management/reviews/visual/TASK-NNN/<完整开发SHA>.md"
}
~~~

## 换机交接

停派后记录每条路线的已验收提交、未合入分支、当前责任人、卡、冻结项、复核结论与下一步。用 handover 核对，按授权同步。另一台机器从 HOME.md 恢复，先检查 sessions，再决定是否重新绑定。旧机未停止前不得恢复同卡执行。
