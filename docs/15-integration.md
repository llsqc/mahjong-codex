# Git 分支与集成

开发提交沿 dev/task-NNN → integration/<路线> → integration/control → main 流动。项目总控直属任务直接进 integration/control。main 只接收已验证里程碑。每条集成分支有独立工作树，禁止在他人树中切换分支或强制重置。

## 新委托的前置检查

执行 [管理手册](../management/README.md) 中的委托、绑定、审计和复核检查。手工路线合并前必须执行 accept 并核对完整 SHA。候选复测失败即停止，不更新 DONE。审核记录单独提交至各自路线，一级集成时核对最终构建与审核对象一致。以下 079/081 仅为历史示例，不重派、不重跑。

## 路线操作示例

在 .worktrees/csharp 运行下列命令。写操作默认采用当前集成分支的路线。已有工作树不要再 open。

```powershell
git status -sb
python scripts/manage.py board --all
python scripts/manage.py audit TASK-079 --scope csharp
git diff --stat HEAD...dev/task-079
```

核对 REVIEW 提交、干净开发树、交接、卡内路径和离线复测。用 git merge --no-ff --no-commit 加上 audit 返回的完整提交号。检查暂存差异并复跑受影响测试。成功后将本树卡改 DONE，记录证据，运行 refresh、verify，再逐项暂存、git diff --cached --check、提交。080 同理。验收失败退回开发树修复，避免未完成合并叠加。冲突涉及其他路线时交项目总控处理。

```powershell
python scripts/manage.py ready --scope csharp
python scripts/manage.py assign TASK-081 --lane cs-domain
python scripts/manage.py verify
git add -- tasks/TASK-081.md management/boards/csharp.md
git commit -m "Assign TASK-081 to cs-domain"
python scripts/manage.py open TASK-081
```

开发者交接后先审核并将对应交接文件带入集成树，再运行 sync。它只同步本路线状态，不复制功能代码。未提交差异需先核对。board --all 读取所有已登记管理树和开发树，缺少管理树时明确标记本地快照。main 的 verify 只核验快照。路线 DONE 仅表示该集成分支验收，main 中的卡反映稳定版。

## 里程碑

子总控提交里程碑 SHA、测试证据和未验项。项目总控用 git merge-tree --write-tree HEAD <SHA> 预检，确认范围后在 control 逐线合入指定 SHA，刷新全局索引、状态与回归证据，验证后按[保护规则](16-acceptance.md)获授权后通过 PR 合入远端 main，再快进本地 main。如果分叉先回 control 解决，不强推。需要回退时在所属集成分支提交 revert，复核依赖和状态后再走里程碑流程。远端推送须获授权。

## 每批与换机同步清单

1. 每张任务在独立树提交。子总控每批验收后列出验收 SHA、路线 HEAD、未提交任务与测试证据。项目总控在每批结束、换机前和稳定里程碑核查 git worktree list、board --all 和各树 git status -sb。不得切换或清理他人的树。换机前对未上云工作逐项列出，不能只看 main。
2. 读取远端实际 refs，刷新本地跟踪引用。用 git rev-list --left-right --count origin/<分支>...<分支> 区分双方独有提交。分叉先协调，禁止强推。核对变更范围和新增历史，不提交凭据、真实日志、截图、模型和构建产物。保留 .gitignore。
3. 每个完成批次都安排同步。项目总控在本次用户授权范围内按已审完整 SHA 普通推送到对应 integration/<路线> 和 integration/control，多分支一起更新可用 git push --atomic。路线可备份已提交派单，主线候选只取已验收节点。开发分支需交接时单独核准。不得使用 --all 或 --mirror，排除 staging/* 和 validation/steam-home。家庭专项仅在其独立授权下同步。授权不足则在交接中列出待推分支、提交及原因。
4. 稳定里程碑在隔离候选树预检，按影响复验，刷新索引与进度。由 integration/control 向 main 提 PR，写明验收范围、证据和暂停项。合并前复核 base 和 head SHA、保护规则及检查结果。使用 merge commit 保留任务历史，禁止绕过保护。不自动发布或打版本标签。
5. 合并后重新获取远端 main 并在干净本地 main 快进。若 main 只多出同树的 PR 合并节点且 control 未继续开发，同步快进 control 并核对远端。子总控有在途工作时不替它合入 main。复核每个目标远端 SHA、未同步项与家庭分支不变，向用户报告 PR 链接和验证范围。
