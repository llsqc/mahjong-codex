# TASK-711 Lite 定向复验

一级指定的匿名主候选及历史回退见[发行草稿](RELEASE-DRAFT.md)。此处三级结论只覆盖原工程 36de4b93cfbb1a1e616274c2f2b2ee9cb6800dec。匿名根提交不同，产品版本和摘要不能混用。QA 另核匿名主包，窗口核验归一级。

## 构建与清单

- 仅使用前批锁定缓存，在 scratch/r41 干净克隆离线运行 build.cmd。前后 Git 干净，返回 0，编译无警告或错误。三级复建 ZIP 为 MahjongCodex-Lite-v0.1.0-rc.1-local3-20270103-031024-bae24bb109.zip，923648 字节，SHA-256 为 `58959417CC63E8B3E48B91D8380D6D3CFCB73A77B59754A8CF31765F64B4BC91`。QA 报告其内部复建 ZIP 摘要 `F61A56A1EE688EE0FA585030C021B6F6A5CC458C9B16742AF0EE0C78BD1A7AEB`，去掉顶层目录后 47/47 逐件一致。日志 scratch/r41.txt、scratch/probe.txt，隔离产物和证据约 337 MiB，保留待核。
- 目录和 ZIP 各 47 件。唯一根 EXE、15 个 DLL、2 个配置 JSON、20 份合成演示、6 份说明和许可、SDK 原始声明、portable.flag 和 SHA256SUMS.txt。未附运行时、运行时清单、外部客户端或模型。签名检查只对本次副本 16 个 PE 读取证书表与 Get-AuthenticodeSignature，16/16 证书表大小 0、NotSigned、无时间戳证书。产品名均为 MahjongCodex Lite，产品版本 v0.1.0-rc.1+完整原工程 SHA，数字版本 0.1.0.1。CompanyName 均为 MahjongCodex contributors，LegalCopyright 均为 Copyright (c) 2026–2027 MahjongCodex contributors。
- 15/15 探针符合预期，原包配独立记录的摘要通过。14 个反例拒绝，包括错宿主搜索位、错入口、错框架、错误版权与产品版本、篡改微软声明与 Apache 许可、单侧缺件或夹带、同步改清单夹带 runtime、错包名及错误摘要。构建时另比对编译源。只操作新建的合成副本。

## 宿主和权利

- SDK 10.0.405 锁定归档校验通过，SDK 模板与 Host.win-x64 10.0.16 apphost.exe 完全相同，SHA-256 为 `AE8F9F4DEAF8CCBCAC32D7513062D3847D14A7B46CBD883BD2EDD6AFA5D49796`。对照[微软宿主搜索选项](https://learn.microsoft.com/en-us/dotnet/core/deploying/)和[位标志](https://github.com/dotnet/runtime/blob/main/src/installer/managed/Microsoft.NET.HostModel/AppHost/HostWriter.cs)，验证固定偏移 151392 为 0C 00 00，即环境变量及全局安装位置，151904 对应 MahjongCodex.App.dll。runtimeconfig 声明 Microsoft.NETCore.App 和 Microsoft.WindowsDesktop.App 各 10.0.0。[官方 Windows 安装说明](https://learn.microsoft.com/en-us/dotnet/core/install/windows)和[官方下载](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)核对桌面运行时要求，用户选择 Windows x64 10.0.x。
- 本轮已确认自有代码、文档和合成截图有权按 Apache-2.0 发布。Apache 原文及项目署名已核对。按微软[总说明](https://github.com/dotnet/core/blob/main/license-information.md)和[Windows 分项清单](https://github.com/dotnet/core/blob/main/license-information-windows.md)识别宿主模板部分，保留 [MIT 原文](https://github.com/dotnet/core/blob/main/LICENSE.TXT)及版权，SHA-256 为 `CFC21F5E8BD655AE997EEC916138B707B1D290B83272C02A95C9F821B8C87310`。ThirdPartyNotices.txt 与 SDK 根文件逐字节一致，SHA-256 为 `387F2A4D457D0885D65589C117DAB1BB9F36F2B8E0DFDCF807855078B05F5450`。原始声明覆盖上游项目，不据此认定全部组件随包。Lite 不分发第 40 批的五项 .NET Library 文件、D3D 编译器或共享框架。须保留上游声明，系统组件另按安装条款处理。自有授权不替代发布批准。

## 隐私、导出与范围

- 项目署名和提交身份均为授权匿名标识。检查非厂商文件未发现本机路径、历史个人标识或所筛常见密钥。根 EXE 含 1 条来自锁定模板的上游 PDB 路径。厂商声明按源件比对，并检查历史身份。筛查不构成无敏感内容保证。
- tests/TASK-711/export.py 仅从固定提交导出 309 个文件，无 Git 元数据、内部交接及历史运行时清单。42 个相对引用含锚点有效，截图哈希匹配，副本重建 20/20 演示。未命中旧邮箱或所筛敏感模式。2 个历史名称形态匹配模块与前批逐字节相同，3+2 处为计时与错误分类用词。旧 TASK-708 探针因禁止外链首轮拒绝 README，在 scratch/check-docs-lite.py 仅将已核对的微软官方运行时链接映射为已知本地文档占位，其余检查不变，8 路径、8 锚点、1 图、3 模板、7 文本、41 用语通过。实际相对引用按导出工具独立核验。
- 未安装运行时、未开窗或实测回退，未验证真实日志、游戏、对局、推理、账号、新系统或历史版本再构建。未全测，未签名、推送、打标签、提 PR 或发布。后续仅待独立复验。

## 复现

使用未占用路径。复建时间、名称及摘要会变，应以该轮独立记录为准。

~~~powershell
$py = (Resolve-Path ../../scratch/tools/python/python.exe).Path
$env:MAHJONG_OFFLINE = (Resolve-Path '../control/scratch/phase36 clean/.build-cache').Path
$rev = '36de4b93cfbb1a1e616274c2f2b2ee9cb6800dec'
git clone --no-hardlinks --no-checkout . scratch/r41
Push-Location scratch/r41
git checkout --detach $rev
git status -sb
./build.cmd
$zip = 'dist/MahjongCodex-Lite-v0.1.0-rc.1-local3-20270103-031024-bae24bb109.zip'
New-Item -ItemType Directory scratch -Force
& $py -B ../../tests/TASK-711/probe.py $zip 58959417CC63E8B3E48B91D8380D6D3CFCB73A77B59754A8CF31765F64B4BC91
Pop-Location
& $py -B tests/TASK-711/package.py "scratch/r41/$zip" "$env:MAHJONG_OFFLINE/tools/sdk.zip"
& $py -B tests/TASK-711/export.py --commit $rev --out scratch/export41
& $py -B scratch/export41/scripts/export_demo_v1.py
~~~
