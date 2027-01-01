# TASK-702 跨进程复盘与存档可靠性自动化

工具只接受明确指定的可信本地离线候选。启动验收器自身的子进程，不启动 App 窗口。运行目录为本树根目录。不要传入外来 DLL、真实日志、个人目录或在写候选。

## 复现

Windows x64，PowerShell 7，.NET SDK 10.0.405。只用本地 feed。基线来自 d6cc4b21281583b3a797d82c5115ccd882b59c3d。先在新树执行以下命令，若候选已备妥可跳过 App 构建与复制，直接指定 $src。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/roaming"
$env:DOTNET_CLI_HOME="$PWD/scratch/home"
$env:NUGET_PACKAGES="$PWD/scratch/cache"
$src='scratch/base/bin/App/debug'
dotnet restore dotnet/src/App/App.csproj --artifacts-path scratch/base --locked-mode --source D:/MahjongCodex/scratch/feed -p:NuGetAudit=false
dotnet build dotnet/src/App/App.csproj --artifacts-path scratch/base --no-restore -p:NuGetAudit=false -m:2 -v:q
if (!(Test-Path "$src/demo-v1")) { Copy-Item -Recurse D:/MahjongCodex/scratch/demo-v1 $src }
dotnet restore tests/TASK-702/Check702.csproj --artifacts-path scratch/tool --locked-mode --source D:/MahjongCodex/scratch/feed -p:NuGetAudit=false
dotnet build tests/TASK-702/Check702.csproj --artifacts-path scratch/tool --no-restore -p:NuGetAudit=false -v:q
$tool='scratch/tool/bin/Check702/debug/Check702.dll'
dotnet $tool baseline $src
$LASTEXITCODE
dotnet $tool archive $src
$LASTEXITCODE
~~~

- baseline 复用 700 的冻结哈希、逐巡序号、独立积分核算及完整候选检查。先在本树 scratch/qa702-随机标识 下复制受信候选模块和 demo-v1。存完 20 场后，独立子进程重新校验样本、打开第 1 场并在第 5 个决策后直接退出 72，跳过 Dispose。另一个新进程重装配、恢复最近完成的第 20 场并从首巡核对到末巡，末巡后主动释放，不再请求结束写入。每个子进程限时 120 秒，前后检查原槽目录文件名及逐文件 SHA-256。仅模拟未完成场中断，未模拟机器断电或写盘瞬间断电。
- 对每场经 FrozenRows 验证的 WebRow 在内存插入重复、删一条、交换相邻条目、截去终止事件，直接交给 MatchCursor。检查拒绝类型和完整流逐决策序号、事件总数。另截断最新槽文件、改写首个决策序号，分别检查 Load 不回退，恢复后核对快照。原槽按既有 match-journal-v1 与 D16 JSON 布局读取。
- 第四阶段一级整合后执行 dotnet $tool candidate $src。它先执行基线检查，再验 History、Open、Export、Import，缺任一接口即失败。仅需单独检查新接口时用 archive，输入 demo-v1 和独立 Replay DLL，先用 Save 写入新的隔离目录。两种模式均验证原槽倒序、两种赛制、回调拒绝、指定槽、坏槽隔离、独立目标导入追加及拒绝后存档不变。可移植内容只按 byte[] 处理，不假定内部格式。损坏、截断、超长输入与拒绝回调不能追加。超长探针为 4 MiB 全零数据，不能单独证明确切长度门限或版本策略。退出 0 才计对应模式通过。

## 实测与边界

两项定向构建均为 0 警告、0 错误。基线 App DLL SHA-256 为 DA4EA2C65B45E24C4107C3B5741845BEB86DB53D3EE62D3A6E5D693C29D2E761，Replay DLL 为 D4FAD7B29CAAFE5EB1DAC4D46D566E17DD95F71687017904034031169C169B00。原始基线输出保留在本树 scratch/final.txt。

- baseline 退出 0。写入进程 44896 完成 20 场及 1498 个决策，保留 20 槽。中断进程 46196 退出 72，重开进程 33244 退出 0，demo-20 共 87 巡逐项吻合，存档未增删或改写。完整游标核对 1498 个决策，通过 80 个坏事件流拒绝检查。损坏及缺失牌谱、破损和语义错误的最新槽均拒绝。
- 旧基线 archive 退出 1，明确提示缺少 MatchJournal.History，符合预期。第四阶段新接口正常路径、最终整合包、界面、实机及真实推理均未验。一级另验候选，不将旧版通过外推到新接口。
