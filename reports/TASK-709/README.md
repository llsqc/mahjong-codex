# TASK-709 离线复建与静态检查

仅本地评审。[草稿](RELEASE-DRAFT.md)记录拟用版本、主候选与回退摘要、兼容性和限制。QA 二级另验主候选并逐项比对，control 负责独立复核及隔离窗口。三级未开窗，未读运行过的目录。

## 来源与结果

在 dev/task-709 执行，Windows x64、PowerShell 7.7.0、固定 SDK 10.0.405，MAHJONG_OFFLINE 指向已核验的只读依赖缓存。基于第 38 批 553544ef3a9d1cf105965696f650abd366ad02bf，从空缓存独立本地克隆复建，前后 Git 均干净。build.cmd 返回 0，0 警告、0 错误。复建 ZIP 为 scratch/r39/dist/MahjongCodex-20270103-023520-282c096a6a.zip，77088651 字节，SHA-256 为 `EB0A6507A70CC59E3FB587D1CA64BBCAF9F268F56042E68C0F78A8E621AB2CA5`。日志 scratch/rebuild.txt、scratch/negative.txt，隔离目录及证据约 751 MiB，保留待核。

- 只读计算总控 p39 和 p37 原始 ZIP 摘要，2/2 分别吻合指定值及第 37 批一级报告。QA 二级另报主候选与复建包内 526/526 一致，外层文件名与时间可不同。
- 复建目录与 ZIP 均 526 项，含总清单。Verify.ps1 另用构建摘要独立解压复核。TASK-706 校验目录、压缩包、清单及演示通过。另按 Git 原件复验 6 份说明及许可、运行时 479/479、合成 JSON 20/20、16 个根 PE（15 个程序集，唯一入口 MahjongCodex.exe）。项目 PE 的 ProductVersion 均为 1.0.0+固定提交号。47 个非运行时文件未发现所筛路径或常见密钥标记。保留 Microsoft .NET Library 条款和 ThirdPartyNotices；外部客户端、权重、训练数据不随包提供。
- TASK-707 探针 10/10。原包通过，9 个反例拒绝，包括更改隐私、运行时许可、演示或应用并同步更新清单和摘要（应用使用独立摘要），目录和 ZIP 单侧缺件、额外脚本及 ZIP 内容差异。TASK-708 检查 8 路径、39 引用（含 8 锚点）、1 张指定合成图、3 模板、7 文本和 41 用语，通过。
- 相对 main 的 6cbdde79266bfc2eea95649c1cacfcd26b6d0ab8，git diff --check 通过。筛查固定树 1794 文件、净变化 62 文件、40 个新增提交中 120 个去重变动路径与版本组合。敏感文件名、用户目录模式、常见令牌、私钥和带认证 URL 均未命中。唯一二进制为已核实的合成 PNG。邮箱形态 3 文件为 SSH 地址或测试示例。盘符形态 292 文件，净变化涉及两份构建说明或报告。另有 1 个作者或提交者邮箱未识别为常见匿名格式，未输出匹配原文。公开前须确认历史资料、路径和身份可披露。规则初筛不能证明无敏感信息，未审完整旧历史、所有编码或远端引用。
- 定向检查无失败。未验真实数据、游戏、账号、联网、全新系统、全测、窗口和实际回退。未签名。公开前须按 RELEASE.md 和 runtime/LICENSE.txt 第 3 节确认有效版权声明、实质功能、下游同意、赔偿抗辩及分发限制，核实 apphost、第三方、贡献和样本权利。未取得发布授权，未推送、打标签或发布。

## 复验命令

以下以全新目录复现，环境变量指向本机批准缓存。新一次构建应使用该次实际输出的目录与独立记录的哈希。总控原始包另用 Get-FileHash -Algorithm SHA256 检查。

~~~powershell
$py = (Resolve-Path ../../scratch/tools/python/python.exe).Path
$env:MAHJONG_OFFLINE = (Resolve-Path '../control/scratch/phase36 clean/.build-cache').Path
git clone --no-hardlinks --no-checkout . scratch/r39
Push-Location scratch/r39
git checkout --detach 553544ef3a9d1cf105965696f650abd366ad02bf
git status -sb
./build.cmd
$folder = 'dist/MahjongCodex-20270103-023520-282c096a6a'
$trusted = 'EB0A6507A70CC59E3FB587D1CA64BBCAF9F268F56042E68C0F78A8E621AB2CA5'
./migration/package/Verify.ps1 -Folder $folder -Extract ../fresh -TrustedZipHash $trusted
& $py -B tests/TASK-706/verify.py dist
New-Item -ItemType Directory scratch
& $py -B tests/TASK-707/probe.py "$folder.zip"
Pop-Location
& $py -B scratch/r39/tests/TASK-708/check_docs.py 553544ef
& $py -B tests/TASK-709/package.py "scratch/r39/$folder.zip" $trusted
& $py -B tests/TASK-709/screen.py
git diff --check 6cbdde7 553544ef
~~~
