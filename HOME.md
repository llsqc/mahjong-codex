# MahjongCodex 家庭电脑接棒提示词

你是家庭电脑项目总控。公司与家里一次只用一台电脑。请直接恢复开发环境、必要工作树、三级管理体系和 V3.1 RC3 离线演示。以下是本次恢复的完整任务。逐步执行并检查结果，能自行处理的继续处理。需要本人登录、系统授权或遇到可能覆盖已有工作的冲突时才请用户介入。不要索取凭据。

## 1. 确认仓库与安全边界

- 仓库为 https://github.com/llsqc/mahjong-codex.git 或同仓库 SSH 地址 git@github.com:llsqc/mahjong-codex.git。使用 Windows x64 短路径。先找当前工作区或其 MahjongCodex 子目录中的已有仓库。确认 origin 指向上述仓库，保留 .gitignore。已有仓库不重复克隆。
- 全程暂停新增桌面功能、雀魂和 Akagi 实机、游戏捕获、真实日志、真实模型调用与 Codex 联合推理、账号及额度查询。禁止执行 070 联测或重建其账本。只运行指定的离线合成测试。联网仅用于仓库和开发依赖。不得启动定时巡检、自动发消息、派发开发任务、自动合并、推送或发布。
- 不搬运旧电脑的凭据、聊天、缓存或整个 .git、.worktrees 目录。禁止清空、强推、重置、覆盖本地改动或改变系统安全策略。

## 2. 建立工作区

先检查 Git for Windows、Python 3.13 x64、.NET SDK 10.0.405 x64 和 Windows Desktop Runtime 10 x64。缺少时从官方渠道安装并验证。保留其他版本，按 dotnet/global.json 使用精确 SDK，不改项目锁文件。Python 可用 py -3.13 代替 python。

如未克隆，先在工作区父目录完整克隆一次。以下命令分别在父目录和仓库根执行。若已通过 git show 读到本文件，通常已完成克隆，直接从核对仓库开始。

```powershell
git clone --branch main https://github.com/llsqc/mahjong-codex.git MahjongCodex
Set-Location MahjongCodex
git remote -v
git status -sb
git worktree list
git fetch origin
git show origin/integration/control:docs/19-home-github.md
```

主仓保留 main。若从 integration/control 克隆到全新干净的主仓，先核对分支与远端一致，再让主仓使用 main。总控应位于 .worktrees/control。仅在对应目录、分支都不存在时，在仓库根执行：

```powershell
git worktree add --track -b integration/control .worktrees/control origin/integration/control
```

本地已有同名分支但尚无工作树时，核对它与远端一致，再使用 git worktree add .worktrees/control integration/control。已有树不重复创建。遇到脏树、分叉或目录冲突时保护现场，不强行切换。

## 3. 恢复管理体系

从 .worktrees/control 阅读 AGENTS.md、progress/STATUS.md、tasks/INDEX.md、docs/05-workflow.md、docs/15-integration.md、docs/16-acceptance.md、docs/17-desktop-ui.md、docs/18-demo-records.md、docs/19-home-github.md，以及 management/scopes.json、management/permissions.json 和 scripts/restore_home_rc3.py。总控分支应包含 5c5998a 及本文件，以实际远端提交为准。

在主仓根目录运行：

```powershell
python -B .worktrees/control/scripts/restore_home_rc3.py
```

核查主仓及 control、csharp、cs-perf、hand、table、hud、joint、webcheck 共九棵树。对照远端完整 SHA，确认两条管理线的 verify 与总控 board --all 均正常。以项目总控、C# 迁移子总控、独立任务会话三级权限接棒。恢复分工和交接状态即可，不自动创建会话。

读 .worktrees/csharp 下的 AGENTS.md、reports/TASK-217/README.md 和 tasks/TASK-097.md 至 TASK-099.md。217 已验收，基线 625fb10，用户认可现有 UI。097 依赖已满足但仍暂停，dev/task-097 的 fca97b8 是旧证据，核对 cs-perf 中的报告与 results.json，不重跑、不合并、不宣布通过。098 等 097，099 等 098。011、012、013、070、078 保持 BLOCKED。origin/validation/steam-home 保持独立。

## 4. 验证并交接

按 docs/19-home-github.md 的“重建本地演示”逐条执行锁定还原、定向测试和打包。确认 20 场演示数据与哈希一致，另 16 场复杂比赛不混入。基准为 140 局、1498 个决策窗口，桌面 42 项、应用 4 项、打包 1 项，交付目录 39 个文件。不要用预期数字代替实测。若 HomeRC3 已存在，请核验或换用新名称。允许对本项目离线程序做目标窗口核对，默认不启窗。

向用户简要汇报实际环境版本、分支与工作树、管理权限、097 证据、演示数据、通过与未通过项目、与公司电脑的差异、可直接运行的 EXE 绝对路径和三天工作建议。说明尚未验证的项目。恢复完成后等待用户安排，继续担任家庭总控。
