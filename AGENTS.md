# MahjongCodex 会话入口

先运行 git status -sb、git branch --show-current、git worktree list 和 python scripts/manage.py check。只在本项目或指定工作树中工作。父级 MahjongCopilot 和外部 Akagi 安装均为只读参考。不要在主目录递归扫描 .worktrees。

## 判断角色
- main 是总控。先读 progress/STATUS.md、tasks/INDEX.md 和 docs/05-workflow.md，运行 python scripts/manage.py board。核实各分支真实状态后安排任务。总控独占全局配置、任务分配、索引和合并。尚未验收的内容不能写 DONE。
- dev/task-NNN 是开发会话。分支对应唯一任务卡，优先读取该卡、对应 modules 文件、docs/04-contracts.md、docs/06-tests.md 和本任务已有交接。总表是建树时快照。卡上工作树与实际目录不符或发现别的会话正在执行同卡时停止并报告。
- “继续开发”按当前分支恢复，不要自行切换分支。指定任务与分支不符时先报告。未分配的 READY 任务由总控认领。遇到未知修改先识别来源，不覆盖他人工作。

## 约束
首版目标见开发计划书.md。四人日麻，首版仅 Steam，网页版暂缓，东风战和半庄战。深度模式每次参考 Akagi，Codex 最终判断。无付费 API 回退，不复制凭据。只看用户选定的牌桌，玩家自行操作。测试使用授权场景和脱敏样本，不上传真实牌局或私人截图。未获授权不发布、不推送、不改全局系统设置。

## 工作与交接
1. 开发会话只写卡内路径。将状态从 ASSIGNED 改为 ACTIVE。有已存在的 ACTIVE 时核实原会话已结束再恢复。公共依赖变更写到任务报告，由总控整合。临时文件使用忽略的 scratch/ 或 .venv/。
2. 按验收项逐个测试，记录命令、输出摘要和未验证项。先做不依赖阻塞项的工作。不要用模拟声称真实集成成功。
3. 将 progress/handoffs/TEMPLATE.md 复制为本任务编号.md 并填写。全部完成写 REVIEW，有客观阻塞写 BLOCKED，提前交接保留 ACTIVE。更新任务卡进度。开发分支不刷新全局状态。
4. 运行 python scripts/manage.py check 和 git diff --check。确认暂存范围后仅提交自己的本地变更，提交标题含任务编号。禁止自动推送、重置、清理其他工作树。回复分支、提交号、验证结果、阻塞与下一步。
5. 若 Git 元数据所在主目录因工作区权限不可写，保留文件和交接，报告具体限制；由总控在对应工作树检查后完成提交。

## 第六至十一批临时限制

用户恢复前暂停全部视觉、捕获、图像、校准及悬浮窗验证。禁止运行 scripts/run_tests.py。仅按任务编号运行非视觉测试。第六至十批仅用离线数据与模拟推理服务，不发起云端模型请求。

第十一批仍禁止云端推理及额度请求。仅 063 及总控验收可显式使用已验证的本机 021 CPU worker 离线分析合成事件，不复制或分发程序及权重。其余会话仅使用模拟服务。
