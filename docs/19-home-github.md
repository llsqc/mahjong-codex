# 公司与家庭电脑接棒 · 第30批

接棒遵守[严格授权方案 A](14-governance.md)。用户授权不随提交、工作树或聊天记录迁移。恢复时只核对进度，不自动联系或启动下级，不接手续写业务。核对 control 与各路线的 permissions.json、workflow.json 和治理脚本，缺失或不一致时保留现场并报告。收到明确的新分发指令后只协调必要二级，一级亲改须用户单独明确指定当次范围。

在项目根打开新会话，读取 [HOME.md](../HOME.md)。新仓库完整克隆，已有仓库先核对所有树的状态，再 fetch 和快进 main。若只为本次读取改用 HTTPS，可用以下命令，不修改 origin。

~~~powershell
git fetch https://github.com/llsqc/mahjong-codex.git "refs/heads/*:refs/remotes/origin/*"
~~~

## 目录与预检

| 目录 | 分支或用途 |
|---|---|
| 主仓根 | main，稳定版本 |
| .worktrees/control | integration/control，项目总控 |
| .worktrees/csharp | integration/csharp，迁移子总控 |
| .worktrees/desktop、features、integration-game、qa、visual | 各自同名 integration 分支，桌面、功能、游戏接入、测试、视觉 |
| .worktrees/hand、table、hud | dev/task-011、012、013，暂停 |
| .worktrees/joint、webcheck | dev/task-070、078，暂停，仅恢复 Git 已跟踪部分 |
| 可选 cs-perf、steam-home | dev/task-097 历史证据、validation/steam-home 独立视觉专项 |

在根目录运行 `python -B scripts/restore_home.py --check-only`，确认计划后去掉 --check-only。脚本依赖已更新的 origin 跟踪引用，自己不联网。逐树核对仓库、分支、工作目录和快进关系。若本地已有分支但工作树缺失，先确认旧目录和提交归属，禁止重置。中断后重新预检。已有可选树参与核对，新建时才需按需加 --with-perf 或 --with-visual。恢复工作树不授权实测。旧脚本名仍可调用。

本次默认恢复 13 棵树。主仓与七棵集成树逐一校验索引或看板，每处准备 20 份合成牌谱。已有不匹配的 scratch/demo-v1 会被保留并阻止恢复。不要复制 .git、.worktrees、缓存、真实配置、截图、账号、日志、模型或 070 账本。历史 097 旧基准仍可从 fca97b8 读取。

## 三级路线换机

交接前用总控树的 manage.py handover 核对每棵树的远端独有、本地独有提交数及未提交工作。该命令不联网，需先核对远端跟踪引用是否最新。按授权同步必要管理线、活跃任务分支及复核记录后再切换机器。仅在本机提交的制度不能由另一台电脑自动恢复。

新版 restore_home.py 从 origin/integration/control 的登记表读取已启用路线，按各路线远端卡片补充在途开发树。缺少对应远端分支时预检停止，先由原机确认是否已同步派单。新路线与 main 都须先具备新版管理脚本。管理树恢复后分别核对看板和合成数据。命令不会启动聊天。旧机的本地代号不迁移，既有绑定必须先核实归属和在线状态。恢复后留在停派状态，按 [管理操作](../management/README.md) 检查，再向用户报告任何差异。

## 构建与验收

Windows x64，Python 3.13，PowerShell 7.2 以上。由 dotnet/global.json 固定 SDK 10.0.405。便携构建需要与 migration/package/runtime-10.0.16.sha256 相同的 Microsoft.NETCore.App、Microsoft.WindowsDesktop.App、hostfxr 10.0.16 x64 及许可文件。保持锁文件和清单原样。

### 第30批本机复建

先核对 [一级总控交接](../CONTROL.md) 与实际构建分支。下列步骤仅适用于 Build.ps1 使用 AkagiLogClient 的日志版。若 main 仍为 PR #5 的 ChromeReader 版本，按该版本的手册核对，并报告差异，切勿混用两版产物。

先完成 restore_home.py 的 20 场演示导出。在已恢复日志版的主仓根目录使用本机可信包源，按实际环境调整路径。脚本默认使用 Program Files 下的 dotnet。若 SDK 10 装在其他位置，给下方构建命令追加 -DotNetHome 参数，指定含 dotnet.exe 的 SDK 根目录。

~~~powershell
$name = 'Home30-' + [guid]::NewGuid().ToString('N').Substring(0,8)
pwsh -NoProfile -File migration/package/Build.ps1 -Task228 -Unified -Feed (Resolve-Path scratch/feed).Path -Name $name
if ($LASTEXITCODE) { throw 'Unified build failed' }
Get-Item "scratch/$name/MahjongCodex.exe","scratch/$name/README.txt" -ErrorAction Stop
~~~

保留整个输出目录。此版无需打包 ChromeReader 或独立模型引擎。实机另需原版 Akagi 持续写入所选会话，见[使用说明](../migration/package/Unified.txt)。离线构建不证明实机或联合推理通过，换机不启动实测。

### 旧版 228 回归（可选）

在主仓执行 `pwsh -NoProfile -File scripts/build_home.ps1`。离线包源可追加 `-Feed D:\NuGetCache`，替换为本机可信的包目录。默认使用本机 NuGet 配置锁定还原。脚本定向运行 218、219、223、225、227 的 App 测试，然后以 228 方式构建独立目录及 ZIP，校验清单。输出在 scratch/Home228-随机编号，重复执行产生新目录，不覆盖用户设置。勿运行全局测试。

[原版 228](../reports/TASK-228/README.md) 在交付机 dist/Portable-228 下，不入 Git。ZIP SHA-256 为 `0F625760AE22721BB976B92787FAA7586A641805E1AC6481FDEBA0C57191FE59`，重建包使用各自的校验值。用户可完整解压后双击 MahjongCodex.App.exe 回放 20 场，或在 EXE 所在目录运行 `.\MahjongCodex.App.exe --synthetic-log` 使用内置合成日志。配置分别为 config/demo.json 和 config/synthetic.json。原 RC3 与 R2 是回退证据，非恢复依赖。缺少旧包时不声称完成旧版回退复验。

## 换回另一台电脑

离开前停止派单，核对每棵树、未提交工作及本地独有提交。按 [同步规则](15-integration.md) 获授权后把需交接的分支推到 GitHub，主线必须走 PR。记录未同步项。另一台电脑从最新 HOME.md 重复恢复。不要同时推进同一分支。
