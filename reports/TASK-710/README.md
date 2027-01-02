# TASK-710 统一版定向复验

[发行草稿](RELEASE-DRAFT.md)中的匿名单根主候选由一级提供，二级独立验收。以下三级实测针对原工程 e1a1b9cedb3e7785a03ee2c1296f14553441efe6，仅作内部交叉核对。不同根提交嵌入的版本和包摘要必然不同。

## 构建与版本

- 首轮 ef2903b 保留在 scratch/r40。演示成功后，输出名重赋值触发后缀参数禁止小数点的校验，构建返回 1。另设输出名后保留原参数约束。修订版在 scratch/r40b 干净克隆离线复建成功，0 警告、0 错误，返回 0，前后 Git 干净。两轮输出日志 scratch/r40.txt、scratch/r40b.txt。含失败现场、临时材料和隔离包共约 1904 MiB，未清理旧资料。
- 三级复建文件 MahjongCodex-v0.1.0-rc.1-local2-20270103-025255-49b3571175.zip，SHA-256 为 `7C4CE6228C99632D898E534A59A681012D753DBA3D6651D567F71DEB6119009E`。目录与 ZIP 各 526 件，479 件运行时、20 份合成演示、根入口及 15 个项目 DLL。16/16 产品版本为 v0.1.0-rc.1+原工程完整 SHA，数字文件版本 0.1.0.1。版本唯一来源为 Unified.txt 首行。
- Verify.ps1 以编译源和构建后记录的摘要分别通过，TASK-706 通过。TASK-707 10/10，TASK-710 6/6，后者同步修改测试副本及清单，拒绝错误产品版本、混用提交、错误数字版本、DLL 冒充 EXE、错程序集及错包名。日志 scratch/negative.txt、scratch/versions.txt。TASK-708 的 8 项路径、39 引用含 8 锚点、1 图、3 模板、7 项隐私扫描和 41 处用语通过。
- deps.json 的 29 个节点和 47 条依赖均能在对应目标静态解析。15 项 project 标识为 1.0.0，14 项 reference 为 1.0.0.0。14 个 project 运行时条目的 fileVersion 为生成占位 0.0.0.0，入口未填该字段。14 个 reference 记录 assemblyVersion 1.0.0.0 和 fileVersion 0.1.0.1。依赖标识与 PE 用户版本分开核对。未手改锁或产物。

## 签名、许可与数据

- 仅读取已核验包内 487 个 PE。证书表、Get-AuthenticodeSignature 和 TimeStamperCertificate 三项核对结果见 scratch/signatures.txt。16 个项目 PE 均无证书表、NotSigned、无签名时间戳。471 个微软运行时 PE 均有证书表、本机状态 Valid 且有时间戳证书。未检查证书库、私钥或主动查询吊销情况，未签名。未将哈希、编译时间或厂商签名等同项目签名。
- SDK 10.0.405 压缩包匹配 dependencies.json 固定摘要。随包 LICENSE.txt 和 ThirdPartyNotices.txt 与锁定 SDK 逐字节相同，MIT 原文与[上游](https://github.com/dotnet/core/blob/main/LICENSE.TXT)相同，SHA-256 为 `CFC21F5E8BD655AE997EEC916138B707B1D290B83272C02A95C9F821B8C87310`。按[总说明](https://github.com/dotnet/core/blob/main/license-information.md)及[分项清单](https://github.com/dotnet/core/blob/main/license-information-windows.md)将 5 个 .NET Library 组件、D3D 和其余 .NET 部分（含 apphost）分列，详见[第三方声明](../../THIRD_PARTY_NOTICES.md)。
- [微软在线条款](https://dotnet.microsoft.com/dotnet_library_license.htm)与随包第 2、3 节内容不同，保留实际原件并说明数据收集及 Windows 崩溃报告。D3DCompiler_47_cor3.dll 原始名、内部名均为 d3dcompiler_47.dll，签名状态 Valid，与[清单](https://learn.microsoft.com/en-us/legal/windows-sdk/redist)的 x64 文件名交叉吻合。仍须按[Windows SDK 条款](https://learn.microsoft.com/en-us/legal/windows-sdk/license)确认适用版本、对应关系和分发依据。版权身份、贡献和样本权限、有效署名、第三方标识、实质功能、下游同意、赔偿抗辩及平台限制等未确认履行。不得据此发布。

## 隐私与导出

- 以本次固定源替换 TASK-709/screen.py 内存副本的检查目标，main 6cbdde7 不变。固定树 1810 文件，净变化 79 文件，新增 56 提交涉及 165 个变动路径和版本组合。常见密钥、敏感文件名、个人目录模式均无命中。邮箱形态 4 文件为 SSH 语法或测试示例，唯一二进制是既有合成图。盘符形态 292 文件，净变化 2 文件涉及说明和报告。新增历史仍有 1 个需要确认的非匿名邮箱，不能公开原仓历史。本卡源码提交作者与提交者均核对为指定占位身份，未修改配置或历史。
- 47 个非运行时文件未命中旧身份、当前工作路径、个人目录、本地仓库 URL 和常见密钥模式。根 EXE 有 1 条 96 字节厂商 PDB 路径，逐字节存在于锁定 SDK apphost 模板中，属上游调试标识。未删除第三方声明或固定项目地址。筛查为有限模式检查，不保证所有编码均排除敏感内容。
- export.py 限指定提交和未创建的目标目录，读取 Git 对象，按统一构建所需源码和还原图、演示生成依赖、文档与许可白名单导出。未复制 .git、管理资料、其他报告或客户端，未初始化或提交新仓。仅副本调整首页和贡献页内部链接、精确放行合成截图。310 文件、42 个相对引用含锚点通过，重用目录被拒，导出副本生成 20/20 合成演示。只有构建指南含示例盘符，未匹配历史邮箱。两个导入模块的 3+2 处历史名称形态匹配，经 AST 确认为计时阶段和错误分类常量，属误报。匿名仓完整构建与主候选验收另由上级记录。

## 复验命令

在本卡树用新路径复现。重建时应换用当轮输出名和独立保存的摘要。

~~~powershell
$py = (Resolve-Path ../../scratch/tools/python/python.exe).Path
$env:MAHJONG_OFFLINE = (Resolve-Path '../control/scratch/phase36 clean/.build-cache').Path
$rev = 'e1a1b9cedb3e7785a03ee2c1296f14553441efe6'
git clone --no-hardlinks --no-checkout . scratch/r40b
Push-Location scratch/r40b
git checkout --detach $rev
git status -sb
./build.cmd
$folder = 'dist/MahjongCodex-v0.1.0-rc.1-local2-20270103-025255-49b3571175'
./migration/package/Verify.ps1 -Folder $folder -Extract ../confirm -TrustedZipHash 7C4CE6228C99632D898E534A59A681012D753DBA3D6651D567F71DEB6119009E
& $py -B tests/TASK-706/verify.py dist
& $py -B tests/TASK-708/check_docs.py HEAD
New-Item -ItemType Directory scratch -Force
& $py -B tests/TASK-707/probe.py "$folder.zip"
& $py -B ../../tests/TASK-710/versions.py "$folder.zip"
Pop-Location
./tests/TASK-710/signatures.ps1 -Folder "scratch/r40b/$folder"
& $py -B tests/TASK-710/package.py "scratch/r40b/$folder.zip" "$env:MAHJONG_OFFLINE/tools/sdk.zip"
& $py -B tests/TASK-710/export.py --commit $rev --out scratch/export40
& $py -B scratch/export40/scripts/export_demo_v1.py
~~~

未开窗、未测真实日志、对局、游戏、账号、推理、全新系统、非统一历史构建或回退启动。未全测、推送、打标签、发 PR 或发布。
