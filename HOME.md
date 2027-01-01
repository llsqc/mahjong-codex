# MahjongCodex 公司与家庭电脑接棒 · 第30批

你是本项目总控。一次只在一台电脑开发。请直接在 Windows x64 恢复当前仓库、必要工作树、三级管理、第30批源码和离线验证环境。最新入口为 MahjongCodex.exe 与 ChromeReader，228 仅供旧版回归。先读 [当前进度](progress/STATUS.md) 和 [只读连接说明](reports/batch30/reader.md)。只在需要本人登录、安装授权或存在本地冲突时请用户介入。不要索取凭据或复制旧电脑的私有配置。

## 1. 核验工作区

- 在当前目录和 MahjongCodex 子目录寻找已有仓库。若没有，优先用已配置的 SSH 完整克隆 `git clone --branch main git@github.com:llsqc/mahjong-codex.git MahjongCodex`，无 SSH 时可使用同仓 HTTPS。不要浅克隆或只抓 main。路径宜短。
- 核对 origin 为 llsqc/mahjong-codex 的 GitHub HTTPS 或 SSH 地址。若 SSH 未配置，可对单次 fetch 使用同仓 HTTPS 与显式远端跟踪引用，不改全局配置。保留 .gitignore。
- 检查 `git worktree list --porcelain`，对每棵树检查分支、提交、未提交改动和冲突。先 `git fetch origin` 并阅读 `git show origin/main:HOME.md`。主仓须为 main，干净且无本地独有提交时才执行 `git merge --ff-only origin/main`。分叉、未提交工作、错树或同名目录冲突时保留现场并报告。禁止强推、重置、清理和覆盖配置。
- 读取 AGENTS.md、progress/STATUS.md、tasks/INDEX.md、docs/05-workflow.md、docs/14-governance.md、docs/15-integration.md、docs/16-acceptance.md、docs/19-home-github.md、docs/migration/gaps-218.md、reports/TASK-228/README.md 和 management 下的权限与路线文件。优先遵守当前用户指令。

## 2. 执行恢复

按 [换机手册](docs/19-home-github.md) 核对 Git、Python 3.13 x64、PowerShell 7.2+、SDK 10.0.405 x64 与 .NET 10.0.16 Windows 桌面运行时。缺项从官方渠道补齐，不卸载已有版本。联网仅限 GitHub 和必要开发依赖。已有可信本地包源时优先离线。

在主仓根目录逐步执行，逐步检查退出码。Python 可替换为 py -3.13。

~~~powershell
python -B scripts/restore_home.py --check-only
python -B scripts/restore_home.py
python -B scripts/manage.py verify
# 已安装 Node.js 时，离线检查只读适配器
node tests/Direct/reader.mjs
~~~

本次基线默认共 13 棵树。脚本恢复主线、总控、六条二级路线及五条暂停分支。已有 cs-perf、steam-home 保留并核对，无需为历史任务批量建树。构建失败时区分环境、测试、包源及私有运行时问题，勿放宽校验。已有原版 228 ZIP 可单独验哈希用于演示，不代表本机重建成功。

恢复后按[第30批本机复建](docs/19-home-github.md#第30批本机复建)核对本机引擎。依赖齐备时构建统一入口，缺少本机引擎时仍完成源码、工作树、管理和离线检查，单列缺项。不要把旧版 228 或无模型的 ZIP 当作完整第30批。不要自动安装浏览器扩展、启动游戏或推理。

## 3. 接管但不派单

换机后继续执行[方案 A](docs/14-governance.md)。恢复环境和工作树只恢复进度，不继承上次分发、启动会话或一级亲改的授权。默认不创建、唤醒、发消息或指派任何下级。核对 permissions.json 的 delegation、角色权限和 workflow.json 后报告差异。即使路线已放行或任务 READY，也先等用户明确本次授权。业务修改由获准二级组织。只有用户明确指定一级直接修改时才由一级亲改该项。

在 .worktrees/control 阅读 management/README.md 和 management/workflow.json。执行 python -B scripts/manage.py sessions 与 python -B scripts/manage.py handover。核对上级、分支、提交、路线上未合入的任务和冻结原因。默认 13 棵树，后续仅按已启用并已同步的路线和在途卡扩展。未启用路线不建树。缺少远端引用、旧制度或本地独有提交时保留现场，不自动补派。绝不复制 scratch/session-bindings.json，旧机确认停工后才可按用户授权重新绑定。

在 .worktrees/control 担任总控，.worktrees/csharp 保留迁移子总控权限。独立开发树只按后续明确授权创建。依靠看板、交接和 Git 恢复上下文，不复制历史会话。核对 218–228 均 DONE，011–013、070、078 为 BLOCKED，099 即使 READY 仍冻结。不要改动家庭视觉专项。不得创建定时器或新开发会话、启动下一批、上传或发布。

仅运行上述离线定向验证。禁止游戏或 Akagi 实机、捕获、真实日志、真实 Codex 通信及联合推理、账号额度检查、运行或重建 070 账本。默认不启窗。最后告知用户实际恢复版本、各分支和工作树状态、验证结果、未验项及已成功构建的 EXE 绝对路径，等待安排。
