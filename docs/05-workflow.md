# 多会话工作流

## 无上下文恢复
先确认当前目录、分支、git status -sb 和 git log -3 --oneline。读 AGENTS.md，按角色阅读必要的卡和交接。总控用 python scripts/manage.py board 查看所有已分配工作树的实际卡片和未提交标记。脚本不检测会话是否在线，不能因没有修改就重复派单。跨分支信息以磁盘、提交和证据为准，禁止从过时索引推断完成。

## 分配
任务卡头部五行字段顺序保持不变。TODO 由索引推导 READY 或 WAIT；前置全部 DONE 才允许分配。总控检查工作范围互斥，填写唯一的小写英文工作树名，改为 ASSIGNED，更新 STATUS.md 后运行 refresh 和 verify。仅提交本轮分配，主树干净后运行 python scripts/manage.py open TASK-编号。每个工作树从已提交的 main 创建，分支 dev/task-编号。分配新任务用新目录名，不复用有未合并内容的工作树。首批已创建。

## 执行
ASSIGNED → ACTIVE → REVIEW → DONE。出现外部依赖改 BLOCKED，保留尝试结果、恢复条件与可复现命令。解除后在原开发树恢复 ACTIVE。只有总控验收并合入 main 才写 DONE。开发者不修改别人的分支和主线；新增任务由总控依序编号并校验依赖。跨卡请求在交接写明。单会话时也沿用同样流程，按顺序进入工作树。

## 集成
1. 确认开发者已停写。总控读取交接和报告，执行 git status -sb、git worktree list、git log main..dev/task-003 --oneline 和 git diff --stat main...dev/task-003。以下以 003 为例。未提交或 BLOCKED 时不合并，不把模拟结论升级为实测。
2. 在开发工作树复跑卡内测试，核对改动边界和敏感文件。总控在干净 main 上逐个执行 git merge --no-ff --no-commit dev/task-003，检查 git diff --cached，解决冲突时保留双方有效变更。无法判断的冲突先记录并请求协调，不强制覆盖。
3. 在合并状态下跑管理检查、该卡测试及受影响回归。验收证据齐全后改卡 DONE，保留工作树名作为历史记录，更新 progress、运行 refresh、verify 和 git diff --cached --check，逐项暂存并提交。不要在已有未完成合并时开始下一项。
4. 保留已合并工作树，标为停用。后续按需清理前确认无未提交、未合入或需保留文件。禁止自动强删。未结束的并行任务只读取本分支快照，若依赖改动由总控协调同步。

## 中断
写明当前文件、执行到哪一步、未提交内容和下次第一条命令。保留工作树，下一次从原路径恢复。若没有交接，先检查 git diff、git diff --cached、未跟踪文件及已有测试再继续。

## 核对工作树与主表

在 main 运行 python scripts/manage.py board，先核对分支、实际卡、提交和交接。board 的任务行优先显示工作树状态，同时列出与主表的差异。主线 verify 检查已注册的未完成任务；已验收旧树不参与回写。

核对完成后，BLOCKED 或 REVIEW 先在主线补充经过审核的交接，再执行 python scripts/manage.py sync 和 python scripts/manage.py verify。sync 只同步干净且分支、路径、编号与工作树名相符的任务状态并重建索引，不复制开发代码，不接受开发树自行标记 DONE。主线卡进度正文和汇总由总控另行核实。refresh 只用于主线卡本身已更新的情况。新克隆缺少工作树时保留已提交状态。
