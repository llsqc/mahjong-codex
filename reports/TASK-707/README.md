# TASK-707 统一版定向自测

基线 5a145a5，最终构建输入 bec48a4c087b050923c5eda9a2d9691ea0808027。仅本地 Windows x64，合成演示。旧分支仍取自身 README、NOTICE 和回退脚本，未重建旧版。

## 源码核对

- 许可取自 https://www.apache.org/licenses/LICENSE-2.0.txt，SHA-256 CFC7749B96F63BD31C3C42B5C471BF756814053E847C10F3EB003417BC523D30。未添加权利人。SDK ZIP 中 LICENSE.txt 与 ThirdPartyNotices.txt 分别为 Microsoft .NET Library 条款和 .NET 上游声明，逐件哈希按 runtime-10.0.16.sha256。对照 src/akagi/Cargo.toml、reports/TASK-004/README.md 区分历史 Rust 依赖、代码许可、内嵌权重和天凤训练数据。
- App.xaml.cs 的无参数入口走 ClientPages，PracticeWindow.Lobby 转入 PracticeDesk.LobbyDesk，刷新才枚举。AkagiSetup、WebStream/Discovery、Tail、PracticeArchive、Rebuild 分别核对路径、元数据、4096 字节尾锚与跳过旧末行、从头补档。Replay/PracticeJournal、PracticeCheckpoints、PracticeRecovery 与 PracticeLibrary 核对本地数据。JournalCommands 的导出路径和 BuiltInLog 的模拟路径另列。
- PracticeWindow.RunAsync 在联合分析前调用 JointAnalysis.WarmAsync。Codex/Protocol、CompactRequest、Transport/CodexLaunch 核对账号和额度预检、请求字段、只读临时会话及外部进程限制。只读源码，未触发相关服务。
- Build.ps1 的 Unified 分支核对编译产物、运行时、演示、说明原件和 portable.flag。Verify.ps1 复核清单与大小写精确的路径集合，独立可信摘要用于防止应用文件连同本地清单及压缩包一起被替换。无独立来源时仅查一致性并告警。

## 命令

在执行树独立克隆，MAHJONG_OFFLINE 指向 QA 已有只读 q36/offline。提交后重现可在克隆检出上述构建输入，从任务树对其 dist 跑两项定向测试。

~~~powershell
git clone --single-branch --branch dev/task-707 --no-hardlinks . 'scratch/final 707'
$env:MAHJONG_OFFLINE = (Resolve-Path ../qa/scratch/q36/offline).Path
Push-Location 'scratch/final 707'
git status -sb
./build.cmd
./build.cmd
Pop-Location
$dist = 'scratch/final 707/dist'
../../scratch/tools/python/python.exe -B tests/TASK-706/verify.py $dist
$zip = (Get-ChildItem $dist -Filter '*.zip' | Select-Object -First 1).FullName
../../scratch/tools/python/python.exe -B tests/TASK-707/probe.py $zip
~~~

## 结果与限制

首轮 d7b71c9 在沙箱内还原时 MSB4184，用户目录 Microsoft SDKs 访问被拒，见本树 scratch/cold.txt。按授权在沙箱外重测，仅构建，未改系统。保留早期克隆 scratch/clean 707、scratch/build 707 及本轮 scratch/final 707。未删除既有资料。

最终冷、热构建 2/2 返回 0，编译 0 警告 0 错误，成功后缓存只余 tools 和 feed。日志 scratch/cold3.txt、scratch/warm3.txt。两包 tests/TASK-706/verify.py 均通过，各 526 件，目录和 ZIP 与清单一致，包括 479 件运行时、20 份演示、15 个程序集及唯一根入口 MahjongCodex.exe，无旧版回退文件。另逐字节比对五份根文档。ZIP 时间和名称会变，未宣称逐字节可重复。

| 文件 | SHA-256 |
|---|---|
| MahjongCodex-20270103-015924-8b26d789a3.zip | 403B5C6430660A4044158D883DF6D759F5ED598C432352CD0856BF805D12C4EA |
| MahjongCodex-20270103-020055-5cf992b50a.zip | 037FEC5600A1947DC3AEC6100E77776B74B672B6F36EBCE41B9F80A7F6A1348E |

在首个最终包上跑 probe.py。首次校验拒绝了执行树 NOTICE 的混合换行，见 scratch/probe.txt。对照 git ls-files --eol，将执行树三个文本文件恢复到提交中的 LF，提交和包均未变化。复测 10/10，详见 scratch/probe2.txt。原包匹配，篡改隐私、运行时许可或演示并同步改写清单和 ZIP 摘要仍被仓库源拒绝。篡改应用 DLL 并同步改写时被预先固定的 ZIP 摘要拒绝。另拒绝目录或 ZIP 单侧缺件、额外回退脚本和 ZIP 单侧改内容。测试只操作临时副本。执行树 scratch 普通文件约 2.73 GiB，保留待上级核对，不自行清理。

未验联网构建、实机或窗口启动与回退、真实日志、游戏、推理、账号与全测。未签名或发布。外部权利、授权链、微软条款的实际履行和发布授权仍待确认。
