# 离线验收与恢复

新增任务先按 [独立复核流程](../management/README.md) 锁定开发提交，执行 manage.py accept。integrate.py merge 同样检查冻结表、委托、审核分支上的证据和完整 SHA。其自动测试范围仍限登记套件，二级采用本线定向复测和人工合并。审核通过、路线 DONE、主线验收与发布授权分别记录。

项目总控在 integration/control 执行。GitHub 已启用仓库规则 30956259 和 30956260。main 只接受 PR，须解决讨论，无强制第二人批准。main 与 integration/* 禁止删除和非快进更新。对远端发布时仍需用户授权，main 不直接 push。用 GitHub PR 完成后再同步本地主线。禁止把未验收派单当作发布版本。

## 第十七批

确认开发会话停写，先看 board --all、交接、测试及 diff，核对范围与敏感内容。按 05 工作流将已审交接和 REVIEW 同步至管理树，提交管理更新，保持树干净。以下命令中的 SHA 取已审完整提交。

```powershell
python -B scripts/integrate.py plan TASK-105
python -B scripts/integrate.py merge TASK-105 --sha <SHA>
python -B scripts/manage.py verify
```

逐卡串行。离线清单 management/regression.json 指定用例，按直接和传递依赖、变更路径选出允许的回归集。未知任务无自动合并权限。只接受本卡 tests、reports、任务卡和交接。先在开发树复测，再用独立 detached 树尝试非快进合并并跑本卡、关联套件和管理测试。空套件、跳过、测试失败、冲突或卡片管理字段变化均停止。通过后在候选提交内更新 DONE、交接和总表，核对两树 SHA 与状态才快进。总控按批次更新进度。已有 C# 路线沿用独立验收流程，不能用 Python 验收替代 .NET 复验。

失败时只对临时树执行 merge --abort，正式集成树不移动。若保留 trial-*，先查状态及额外文件再处理。不得强制清理。已合入后发现问题，检查依赖，在所属路线用 git revert -m 1 <合并提交> 生成回退提交，核对卡片和索引后回归，不重写历史。

## 工作树归档

开发会话已停止且无后续写入才考虑归档。先运行 python -B scripts/integrate.py archive TASK-100 --sha <完整开发提交>。默认仅预检。确认分支归属、DONE、已合入、无脏文件、无忽略项、无相关 stash，确认不再依赖这棵树并获准清理后才追加 --apply。脚本创建 .worktrees/archives 下的本地完整历史 bundle，验证后使用不带 force 的 git worktree remove，保留原分支。归档文件仅限本地。已有 bundle 不覆盖。可用 git worktree add ../webcases dev/task-100 恢复目录。若分支丢失先以 git bundle verify 检查，再从 bundle 中 fetch 对应 ref。
