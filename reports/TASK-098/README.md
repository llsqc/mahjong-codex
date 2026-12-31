# TASK-098 · Windows x64 离线便携候选

基线 integration/csharp 45115ba，派单 0926601，main b54bc77。正式 V3.1 主页，默认使用 20 场离线演示。仅供内部测试。原 RC3 的 39 个文件另行保留。

## 交付

目录 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-bundle/scratch/。

- MahjongCodex-V31-Portable-win-x64-098.zip，76,818,819 字节，SHA256 为 8FCD233DB0B6675F7D2E83C6633DC91402CBAAF225F61DFA0706DC1633098CA9。相邻 .zip.sha256 供核对。
- 整包解压至本地可写目录，进入同名文件夹，双击 MahjongCodex.App.exe。使用系统 Windows x64，保留完整目录，无需用户安装 SDK、.NET 或 Python。不要直接在 ZIP 中启动。
- 解压后 524 个文件共 182,060,214 字节。SHA256SUMS.txt 覆盖其余 523 个文件，自身 SHA256 为 0FE066BCFF4FCBB20EECF62A4FA9890092EF0FC90CFA316DA38B1F74DF120B7D。EXE 的 SHA256 为 E65EFEEFBC871B58D6AF5D6D71DBDE0ED72B333ACCF5C5DA4C753AA5AE955A45。首次启动后新增 config/demo.json。
- 旧包位于同级工作树 cs-render/scratch/MahjongCodex-V31-win-x64-217rc3.zip，SHA256 为 5E9E1E2664625B3F9D95F31C3A2FB32314FFD48FC13C42FE0D437245D40C72AA。

## 构建和许可核对

SDK 10.0.405，PowerShell 7.7.0，Windows x64。通过 Portable.targets 为 App 单独指定 AppHostDotNetSearch 为 AppLocal;AppRelative，AppHostRelativeDotNet 为 runtime。MSBuild 命令行转义的分号无法被此 SDK 识别，改由目标文件直接传入两个搜索项。原生 PE 头为 AMD64。框架依赖发布配私有运行时。runtimeconfig 的 10.0.0 为主次版本基线，目录内唯一可选补丁与实载版本均为 10.0.16。

- 自有 15 个程序集、原生启动器和两份依赖配置采用文件白名单，核对 deps 仅含项目程序集及其引用。20 份 JSON 逐个对照 DemoLibrary 冻结哈希。无 SDK、Python、模型权重、真实日志、个人设置、外部 worker、调试符号或测试包。
- [运行时清单](../../migration/package/runtime-10.0.16.sha256) 固定 479 项。来自本机 Program Files/dotnet 的 hostfxr 1 项、NETCore 189 项（含标准 createdump.exe）、WindowsDesktop 287 项以及 LICENSE.txt、ThirdPartyNotices.txt 原文。许可文件 SHA256 分别为 7F6839A61CE892B79C6549E2DC5A81FDBD240A0B260F8881216B45B7FDA8B45D 和 387F2A4D457D0885D65589C117DAB1BB9F36F2B8E0DFDCF807855078B05F5450。见 [NOTICE](../../migration/package/NOTICE.txt)。未引入额外包。对外分发前需另外核对授权和许可条件。
- 便携标志 portable.flag 控制真实演示设置保存。仅存离线偏好，不存来源、日志路径或账号。首次启动建立默认值，应用时校验、同目录临时写入后替换。损坏文件保留并提示，缺 demo-v1 时阻止回落原设置。无标志的 RC3 行为不变，演示设置仅驻内存。旧版非演示入口仍使用原路径。用户迁移只需在两边退出后复制便携版 config/demo.json 到独立的新目录。不要将个人数据装入包。
- 停用候选时先退出该目录实例。保留已验证的原包，另解压原版。在便携目录运行下方命令，传入旧版 EXE 的父目录。脚本核对原版 39 项及私有运行时 479 项，拒绝额外文件和哈希不符，仅给 RC3 子进程指定私有 DOTNET_ROOT_X64 和 DOTNET_ROOT。若私有运行时损坏，应从重新解压且验过 SHA256 的便携目录执行。不要覆盖原版或原设置。

~~~powershell
.\Rollback.ps1 -Previous "D:\原版目录\MahjongCodex-V31-win-x64-217rc3"
~~~

## 复跑步骤

在对应工作树根使用 PowerShell 7。前提是 scratch/demo-v1 已有 20 份冻结数据，旁边的 csharp/scratch/packages 为本地包源。每次指定未使用过的新输出名。Verify 不带 -Run 只核验解压内容。-Run 仅用于授权的本程序离线启动与正常退出。

~~~powershell
$feed = (Resolve-Path ../csharp/scratch/packages).Path
$name = 'Portable098-recheck'
& ./migration/package/Build.ps1 -Name $name -Feed $feed
$env:MAHJONG_DEMO_TEST_ROOT = (Resolve-Path "scratch/$name").Path
Push-Location dotnet
dotnet restore ../tests/TASK-098 --locked-mode --source $feed -p:NuGetAudit=false
dotnet restore tests/App.Tests --locked-mode --source $feed -p:NuGetAudit=false
dotnet test ../tests/TASK-098 --no-restore -c Release
dotnet test tests/App.Tests --no-restore -c Release --filter 'FullyQualifiedName~Task209|FullyQualifiedName~Task216|FullyQualifiedName~Task217'
Pop-Location
& ./tests/TASK-098/Verify.ps1 -Zip "scratch/$name.zip" -OldZip ../cs-render/scratch/MahjongCodex-V31-win-x64-217rc3.zip -Run
~~~

## 开发树证据

- 098 Release 2/2，通过真实 PreferenceEditor 保存再构造控制器读取、独立副本、无标志、无数据目录、异常文件、非法透明度和重复按键。209、216、217 Release 5/5，合成数据 20 场、140 局、1498 窗口。未更改界面样式或共享契约。
- scratch/便携 复验 c1abb246 下分开解压。候选进程 35120 和 144016 将 PATH 限为系统目录、两个 DOTNET_ROOT 设为不存在路径，工作目录位于程序目录外。第一次生成默认偏好，第二次用独立的 safe、0.75 合成配置副本，退出后副本哈希不变。候选均退出后脚本启动原 RC3 进程 70116，三个程序均出现 Mahjong Codex 主窗口并正常退出。
- 三次进程模块路径均指向候选目录下 runtime/host/fxr/10.0.16/hostfxr.dll、runtime/shared/Microsoft.NETCore.App/10.0.16/{hostpolicy,coreclr}.dll 和 runtime/shared/Microsoft.WindowsDesktop.App/10.0.16/wpfgfx_cor3.dll。未见系统 dotnet 或 Python 模块。原版文件和 20 份演示逐个核对，原用户设置存在性或摘要、父进程 DOTNET_ROOT_X64 均未变。没有读取实际牌局或记录用户配置内容。
- 本机装有全局 .NET，验证了私有加载路径，未在另一台净机实测。未进行游戏、截图、采集、账号、联网、真实推理、全局测试、对外发布、推送或 099。

## 迁移树独立复验 DONE

已审 ddcea50b3325fcb2d96d45d8374794f99ff0ca23。integration/csharp 独立构建 scratch/V31-098-integration.zip，仅用于复验。锁定离线还原，098 2/2、209、216、217 共 5/5。scratch/便携 复验 71edb9d1 下的候选进程 218596、96652 与回退 RC3 进程 202576 均使用该测试包内 10.0.16 的四个指定模块，窗口正常关闭、返回码 0。候选配置副本、原设置与原版文件保持不变。回退流程不依赖系统已安装的桌面运行时。实测主机装有全局 .NET，仍需区别于净机验证。

两包相对文件名一致，479 项运行时及许可、20 份合成数据逐字节相同。独立构建的程序集、EXE 和总清单摘要有差异，5 个随附文本的换行符由 Git 规范化。未声明可逐字节复现。Verify.ps1 会按当前构建树核对随附文本，应用于本树新构建的 ZIP。另在集成树独立核对开发树交付 ZIP 的固定 SHA256、CRC、524 项与内置清单。交付认准本报告开头 8FCD233D 开头的 ZIP，不以重建件替换。无净机或真实链路结论，未启动 099。
