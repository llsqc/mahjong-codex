# 三级管理与委托

| 角色 | 工作树与权限 | 交付 |
|---|---|---|
| 项目总控 | control 管理登记表、全局契约、跨线依赖和 001–078、100–199 | 汇总路线、验收里程碑、维护 main |
| 路线子总控 | 同名独立集成树，负责本线规划、编号、派单、并行会话、复测、退回、解阻、合并和推进 | 单独路线看板、交接、已验收提交 |
| 开发会话 | dev/task-NNN，只改卡内路径，可提交 ACTIVE、BLOCKED、REVIEW | 提交、报告和交接，等待所属总控验收 |

C# 子总控接管 079–099，200–299 预留给迁移增量。仅在批准的目标内立项。可协调 dotnet/ 和 migration/ 内部接口、依赖与锁文件。079 已审查的 .gitignore 例外只限三个构建忽略项。旧 Python 只读，100–104 仍由项目总控负责。099 等实机步骤继续冻结。不得新增真实 Codex 推理、额度查询、实机采集、真实日志接入、推送或发布。

权限来自 management/scopes.json 和 management/permissions.json。脚本按当前分支、编号和角色校验写操作。audit 比较分叉点到开发提交的路径，只检查路线外边界。验收人还要核对卡内细分路径、共享文件和测试证据。普通 Git 命令不受脚本强制限制。权限不改变操作系统、网络或账户授权。

## 增设同级路线

1. 项目总控确认目标和负责人，在 scopes.json 新增名称，例如 visual 对应 {"role":"subcontroller","ranges":[[300,399]],"paths":["visual/"]}。目录必须独占，不能与 dotnet/ 等已授权目录嵌套。若需要共享工程先拆分所有权。检查名称与已有工作树、编号无冲突。
2. 在 control 运行 python scripts/manage.py check 和管理测试，提交登记。执行 git worktree add -b integration/visual ../visual HEAD。在新树运行 python scripts/manage.py refresh 和 verify，提交独立看板。向子总控发送 prompts/sub-controller.md，替换路线信息。
3. 新卡使用 tasks/TEMPLATE.md，运行 next 取可用编号。前置完成以本树已合入的证据为准。跨路线依赖由项目总控集成后同步给依赖方，不能仅据其他看板放行。角色撤销前停派、核对未合入工作并保留分支和记录。
