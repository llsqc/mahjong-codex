# Windows x64 统一日志版发行流程

Copyright (c) 2026–2027 MahjongCodex contributors。项目自有代码、文档及合成截图按 Apache-2.0 许可。Lite 第 3 份候选不含系统运行时，请另装 [.NET Desktop Runtime 10.0.x](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)（Windows x64）。

[下载 Lite v0.1.0-rc.1 预发布版](https://github.com/llsqc/mahjong-codex/releases/tag/v0.1.0-rc.1)。RC1 沿用已验收的第 3 份候选，未签名。标签 v0.1.0-rc.1 指向该 ZIP 的实际构建源码 b6b564168ed53aebb303331f3af249382afa8a37，独立于 main 的开发历史。包内文档保留构建时状态。程序入口 MahjongCodex.exe。随包 README.txt 首行对应统一版版本与本地候选序号。文件名含两者，时间和随机号只区分产物。核对主程序和 15 个自有 DLL 的产品版本（版本号加完整提交 SHA）及数字文件版本（末段为 rc 序号）。历史候选仅供回退。

1. 在本地草稿记录拟用版本 v主.次.修订、候选序号、完整提交 SHA、改动、兼容性、已知限制、回退版本及复核人。候选变更须另编号并重验，不覆盖旧包。
2. 从可信干净克隆运行 build.cmd。离线目录与工具版本见仓库 migration/package/Build.md。记录命令、返回码及 dist 下 ZIP 的 SHA-256，独立保存摘要。只用返回码 0 的新目录、ZIP 和同名 .zip.sha256。不要重压运行过的目录。
3. 核对隔离取得的可信摘要，使用同一提交的 PowerShell 7.2+ 脚本复验，传轻量版目录路径、全新解压路径和原始摘要。目录与 ZIP 须各含 47 个文件，包括 20 份演示、15 个程序集和唯一根 EXE。构建时另对照编译输出。随包清单及相邻摘要可以被同时替换，单独使用不能证明来源。

~~~powershell
Get-FileHash -Algorithm SHA256 -LiteralPath "$folder.zip"
./migration/package/Verify.ps1 -Folder $folder -Extract $fresh -TrustedZipHash $trusted
~~~

4. SHA-256 用于与独立可信摘要比对，不能证明签发者身份。项目程序没有 Authenticode 签名或签名时间戳。另装运行时的厂商签名不覆盖本项目。公开前另核实签名方案和用户风险提示。
5. 在授权范围内独立验证新目录启动、合成练习、复盘和上版回退，记录命令、结果、失败与未测项。任何校验失败立即停用，保留证据。退出后切回已验旧版的完整独立目录；旧记录仍在各自目录。保留新版数据，未验证兼容性前不要跨版覆盖。
6. 公开前复核版本、来源、署名和隐私，保留 Apache 原文、NOTICE、apphost MIT 原文和随包 ThirdPartyNotices.txt。按[第三方声明](THIRD_PARTY_NOTICES.md)核实组件和依赖的使用及分发条件。旧便携版另含 Microsoft 运行时及其他组件，须按当时材料独立核对，不适用 Lite 的清单或许可判断。独立验收通过且取得明确发布授权后方可另行安排对外操作。
