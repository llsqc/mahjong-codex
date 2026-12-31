# Git 分支与集成

开发提交沿 dev/task-NNN → integration/<路线> → integration/control → main 流动。项目总控直属任务直接进 integration/control。main 只接收已验证里程碑。每条集成分支有独立工作树，禁止在他人树中切换分支或强制重置。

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
