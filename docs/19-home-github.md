# 家庭电脑接棒 · GitHub 方案 A

从 main 根目录的 [HOME.md](../HOME.md) 接棒。只使用一台电脑开发。项目根目录保留 main，在根目录打开 Codex，便于访问同级工作树。无需迁移 Codex 私有目录、登录状态、模型或旧工作树缓存。新会话以任务卡、分支与交接为准。

## 首次恢复

选 Windows x64 短路径，在空工作区执行。Git 使用已有的 GitHub 身份，认证失败请在本人电脑完成登录。不要把凭据发到聊天。安装 Git for Windows、Python 3.13 x64、.NET SDK 10.0.405 x64（dotnet/global.json 禁用滚动），核对 Windows Desktop Runtime 10 x64。需要下载时使用官方渠道。首次 NuGet 还原需要可用包源，禁止改变锁文件或升级到别的 SDK。

~~~powershell
git clone --branch main https://github.com/llsqc/mahjong-codex.git MahjongCodex
Set-Location MahjongCodex
python -B scripts/restore_home_rc3.py
~~~

逐行检查退出码。需要时用 py -3.13 代替 python。若已有仓库先检查 git remote -v、git status -sb、git worktree list、git fetch origin 及分支差异。已有的同名工作树不得重复创建。本脚本用于首次恢复此快照及相同快照复核，不会拉取或重置已有树。出现分叉、目录冲突、未提交工作、远端漂移或缺引用时停止并单列。若采用 SSH 克隆，后续命令相同。禁止浅克隆或只取 main。

## 角色与版本

- 项目总控在 .worktrees/control 的 integration/control。先读 AGENTS.md、progress/STATUS.md、docs/05-workflow.md、docs/15-integration.md。主表来自本树，跨线进度执行 python -B scripts/manage.py board --all。行政上的分支记录与实树状态分别核对。
- 迁移子总控在 .worktrees/csharp 的 integration/csharp，217 已验收，基线 625fb10。读取该树 reports/TASK-217/README.md、tasks/TASK-097.md 和管理脚本。沿用总控的视觉验收规则。若以后获准恢复开发，再按项目总控、迁移子总控、独立任务会话三级派工。首次只恢复环境与权限分工，不启动开发会话、定时器或自动合并。
- .worktrees/cs-perf 的 dev/task-097 保留 fca97b8 旧基准。用 git show fca97b8:reports/TASK-097/results.json 查看原始数据。097 的验收状态以 integration/csharp 的任务卡为准，DONE 时核对该树 reports/TASK-097/after-217.md 与 verify-217.json，results.json 仅为旧版记录。若与主线状态不同，分别报告两个分支及提交。恢复时不重跑、不合并、不推进 098。
- 011/012/013/070/078 的源码树保留 BLOCKED。070 原测试仅限原机，禁止运行、重新占位、重建账本或查询账号额度。不得打开游戏、读取真实日志、捕获游戏画面、执行真实推理或启用实时链路。家庭视觉专项保留 origin/validation/steam-home，不切换、不合并。完成任务的历史树不必重建。
- 保留 V3.1 RC3、暂停新桌面功能。仅离线合成演示。脚本还原 9 棵树（含主仓库），复验 main 和两条集成线。在 main 生成 20 场合成数据，并向 control、csharp、cs-perf 提供哈希一致的本地副本。历史分支未带开发机绝对路径的本地依赖，不应自动执行旧脚本。

## 重建本地演示

从主仓 main 构建已验收版本。先完成恢复或在 main 运行 python -B scripts/export_demo_v1.py，确认 scratch/demo-v1 有 20 场，再运行测试。先确认 SDK 与运行时版本。下列命令按顺序单独执行，每一步检查退出码。包源可使用按原锁文件还原的本地缓存。禁止执行整仓测试。

~~~powershell
Set-Location dotnet
dotnet --version
dotnet --list-runtimes
dotnet restore tests/Desktop.Tests --locked-mode
dotnet restore tests/App.Tests --locked-mode
dotnet test tests/Desktop.Tests --no-restore -c Release --filter 'FullyQualifiedName~Task210|FullyQualifiedName~Task211|FullyQualifiedName~Task212|FullyQualifiedName~Task213|FullyQualifiedName~Task214|FullyQualifiedName~Task215'
dotnet test tests/App.Tests --no-restore -c Release --filter 'FullyQualifiedName~Task216|FullyQualifiedName~Task217'
Set-Location ..
./migration/demo/Build.ps1 -Name HomeRC3
~~~

输出位于主仓 scratch/HomeRC3/MahjongCodex.App.exe。构建脚本包含 209 包内定向回归，保留整个目录。若输出已存在，先核对历史交付，再使用新名称，禁止覆盖。公司验收基线为 42+4+1 项、20 场、140 局、1498 个决策窗口、39 文件。本机重建不承诺二进制逐字节一致。若 PowerShell 受限，检查脚本后按项目许可逐条执行，不修改系统策略。重建后不自动启窗。

## 换回另一台电脑

切换前停止派单，核对各树状态，记录当前分支、提交、测试、待办与未提交内容。经用户授权后按 docs/15-integration.md 推送需要交接的已审分支，并比对远端引用。切换后先 fetch，按完整 SHA 对干净目标树逐个快进。分叉进入人工评审，禁止强推、重置或把旧任务直接并入主线。main 仍走 PR。不要在两台电脑上同时推进同一条线。
