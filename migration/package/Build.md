# 从新克隆生成 Windows x64 本地候选

默认构建 Lite，不随包分发运行时。运行程序须另装微软官方 [.NET Desktop Runtime 10.0.x](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)（Windows x64，建议最新补丁）。在可信的本地 Git 克隆根目录，用 64 位终端执行以下命令。

~~~powershell
.\build.cmd
~~~

需要 Windows x64、系统自带的 Windows PowerShell 5.1 和 PATH 中的 Git for Windows，普通用户对克隆目录有写权限，建议使用较短路径并留出 4 GB 可用空间。首次默认需要访问下述官方依赖源。仅构建时无需系统安装 .NET、Python、PowerShell 7，无需游戏、账号、模型、旧 scratch 或其他开发树。只在启动的脚本进程使用 ExecutionPolicy Bypass，不修改系统策略或持久 PATH。如组织策略禁止脚本，请在获准的构建环境执行。

入口在 PATH 中优先使用可信的 x64 PowerShell 7.2+。找不到可用版本时，系统 PowerShell 从 [PowerShell 官方发行页](https://github.com/PowerShell/PowerShell/releases/tag/v7.7.1) 获取 PowerShell-7.7.1-win-x64.zip，SHA-256 固定在 Prepare.ps1。其余依赖按 [dependencies.json](dependencies.json) 从 Microsoft、Python.org 与 NuGet.org 获取，包括 .NET SDK 10.0.405、Python 3.13.9 嵌入版和 13 个锁定包。所有归档首次放入缓存前以及复用时均校验 SHA-256。

## 统一版版本

[Unified.txt](Unified.txt) 首行是构建版本唯一来源。当前为 v0.1.0-rc.1 Lite 第 3 份本地候选，目录和 ZIP 使用 MahjongCodex-Lite-v0.1.0-rc.1-local3- 前缀。产品版本由 v 开头的版本号、加号和完整提交 SHA 组成。数字文件版本末段取 rc 序号，本版为 0.1.0.1。local3 区分重建批次，不改变 rc 序号。deps.json 内的 1.0.0 和 1.0.0.0 分别是项目与程序集引用标识，用户版本见 PE 产品版本和随包说明。

优先运行 build.cmd。维护者从干净检出直接运行 Build.ps1 -Task228 -Unified 时，-Name 只填本次唯一后缀，仍需准备锁定 SDK、本地源与演示。归档构建由引导脚本传入实际源提交。复核用同一提交的 Verify.ps1，默认核对该检出的 HEAD。独立取得的 ZIP 摘要不能用待验文件自算的值替代。

## 离线构建

在可信联网机器按 dependencies.json 的 url 下载原始文件，按 path 保存，并补齐 tools/pwsh.zip（上面的官方 ZIP 原样更名）。也可从成功使用便携 PowerShell 构建的机器复制 .build-cache 下的 tools 和 feed 两个目录。离线目录形如 D:\deps\tools\sdk.zip、D:\deps\tools\python.zip、D:\deps\tools\pwsh.zip、D:\deps\feed\*.nupkg。已安装可用 PowerShell 7 时可省去 pwsh.zip。

~~~powershell
$env:MAHJONG_OFFLINE = 'D:\deps'
.\build.cmd
~~~

设置该环境变量后，缓存缺项只从指定目录读，绝不回落下载。已有完整缓存时可指向空目录。新开终端恢复默认。缓存优先，错误哈希直接停止。

## 产物与恢复

- 入口显示 Git 提交号。只打包 HEAD 的指定源码，已跟踪构建输入有改动时停止。通过 git archive 导出到本轮独占的 .build-cache 子目录；未跟踪文件、工作树旧 scratch、历史包和用户配置不作为输入。
- 从合成样本重建演示，复用 Build.ps1 -Task228 -Unified，以独立本地源执行 --locked-mode 还原。逐项检查系统框架依赖、20 份演示、15 个项目程序集、唯一根入口及解压后的 47 个文件（含 SHA256SUMS.txt）。宿主查找可信环境变量指定的位置和系统安装位置，不使用历史包内的 runtime。
- 仅使用返回码 0 的输出。dist 下新增 MahjongCodex-Lite-版本-local候选序号-时间-随机号 目录、同名 .zip 和 .zip.sha256。完整保留解压目录，入口为 MahjongCodex.exe。可用 Get-FileHash 对照 .zip.sha256。回退时直接选之前的完整目录，旧包不会被覆盖。这里只生成本地候选，不启动程序、不发布。
- 失败时看第一条错误。缺依赖请补齐离线目录或检查官方源；校验不符时停止使用可疑文件，核实来源后换用新克隆和可信离线目录，不放宽校验。还原失败请核对 Git 版本、锁定包、SDK 目录读取权限和可用空间。避免同一克隆并发构建。
- 成功后只释放本次解压的临时目录。失败或文件占用时可能保留 .build-cache 下的随机目录供排查；下次使用新目录。确认无任务在运行后，可将整个 .build-cache 改名保留，再运行同一命令重建。不要用上述方法处理 dist、scratch 或历史资料。
