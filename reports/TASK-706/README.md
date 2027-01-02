# TASK-706 离线定向自测

Windows x64。首轮实现 456eed430e1586bbd78b3826be2f2e2f8e89ffec；补充操作指引及临时目录释放失败的非零退出后，复建实现 3a88dcd0cb6d1273122d29a56a574d3d783b3885。交接提交仅增加报告、状态和独立校验，最终 SHA 待两级复验。

## 复验

在本地 Git 源树用新的目标目录，以下命令在同一 PowerShell 终端执行。示例离线源按 [指南](../../migration/package/Build.md) 准备。开发试验使用 QA 提供的只读归档。SDK SHA-512 与本机官方 releases.json 中 10.0.405 win-x64 ZIP 一致；Python 3.13.9 嵌入版与 13 个 NuGet 包按既有可信归档固定 SHA-256，并执行锁定还原。便携 PowerShell 7.7.1 使用一级核实的官方 SHA-256。

~~~powershell
git clone --no-local --single-branch --branch dev/task-706 . 'scratch/净版 三'
$env:MAHJONG_OFFLINE = 'D:\deps'
$original = $env:Path
$env:Path = "$(Split-Path (Get-Command git.exe).Source);$env:SystemRoot\System32;$env:SystemRoot"
Push-Location 'scratch/净版 三'
.\build.cmd
$env:Path = $original
$env:MAHJONG_OFFLINE = (New-Item -ItemType Directory -Path scratch/empty -Force).FullName
New-Item -ItemType Directory -Path scratch/demo-v1
Set-Content scratch/demo-v1/demo-01.json TASK706_PRIVATE_SENTINEL
.\build.cmd
Get-Content scratch/demo-v1/demo-01.json
git status -sb
Pop-Location
../../scratch/tools/python/python.exe -B tests/TASK-706/verify.py 'scratch/净版 三/dist'
~~~

## 结果

- 正向 2/2。空缓存、无预装工具 PATH 的首轮和快进至上述复建实现后使用现成 pwsh、空离线源的重复构建均 exit 0，编译 0 警告、0 错误。每轮锁定还原 17 项，重建 20 份演示，目录与 ZIP 各 524 个文件，479 份运行时、15 个项目程序集、根目录唯一 MahjongCodex.exe。运行时子目录内的 createdump.exe 按清单校验。工作树干净，缓存仅 tools、feed。
- 独立核对 2/2。两包 ZIP 和目录逐字节相符，清单、演示基准、旧包哈希均通过。非运行时文件未检出克隆路径、.worktrees 路径或模拟私有标记，原模拟文件内容不变。这些检查覆盖指定标记，不代表完整敏感信息或许可审计。
- 负向 2/2。在独立 scratch/bad 克隆中分别以纯文本 corrupt 作为 .build-cache/tools/sdk.zip（已有 pwsh）与 .build-cache/tools/pwsh.zip（最小 PATH），运行同一入口，各明确报告 SHA256 mismatch、返回 1、dist 无产物。
- 早期失败保留。WinPS 模块自动加载问题已改为显式导入。沙箱阻止 MSBuild 读取本机 Microsoft SDKs，获准在沙箱外运行上述离线构建后通过。未测默认联网下载、文件占用、真实净机、应用启动、视觉、游戏、账户、真实日志或推理，未全测、推送、发布。

## 本卡本机证据

本卡 scratch/净版 三/dist，按轮次列 ZIP SHA-256。

- MahjongCodex-20270103-013748-f6dfecd55c.zip 397DB00755C7AB14179EF2F11637FB5EB8D0D9D8A3D684D2B71D715F87B9C094
- MahjongCodex-20270103-013930-567a4dc610.zip 723D25068C0E08C94AE6587925E25623A183A398E0F9D5C595E7EAD9915A2869

本树 scratch 中净 克隆、净版 二、净版 三、bad 分别占 1208209224、1823327816、983974463、14783468 字节。前两者为失败现场，后两者为复建与反例。全部保留待授权处理。
