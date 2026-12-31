# TASK-700 离线整场验收工具

## 实测范围

Windows x64，.NET SDK 10.0.405、Desktop Runtime 10.0.16。仅离线合成数据，测试工程独立于生产代码，所有产物在当前树 scratch。生产整合包尚未到位，以下结果只验证工具。

- 在 c352816a8776e3343adeda58e5589640f32b7167 的 App 定向构建上通过 DemoLibrary.LoadAsync 导出 expected.txt。每行依次为场次 ID、冻结文件 SHA-256、事件数、逐局决策序号（竖线分局，逗号分巡）。此表独立于待测包，禁止从受测版本自动刷新。
- selftest 退出 0。东风和半庄各 10 场，共 140 局、13,826 个事件、1,498 次决策。逐场输出核算积分，立直扣点和和牌增减逐座结算，每局验算初始分及总分，终局比对 final_scores。模拟正向 20 场通过。少巡、多巡、倒序、提前保存、未保存、错场、事件数偏差、积分错误、记录序号错误、样本损坏及缺失 11 项全部拒绝。
- 同一基线作为 candidate，DemoLibrary projection OK，随后缺 MatchComposition 退出 1，符合预期。
- QA 提供的临时合成夹具副本 scratch/fixture，App DLL SHA256 8170C6E64284BFE40920179E349715D40B505B21F027AAEB6B5FD020B60A80AF。candidate 退出 0，20 场逐巡、保存、重开成功。首巡退出无保存，损坏和缺失分别拒绝为 InvalidDataException、FileNotFoundException，记录不变。该夹具仅用于核验反射调用，未入库。

## 复测

在本树根目录使用 PowerShell 7。下列命令只向本树 scratch 写构建产物。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
dotnet restore tests/TASK-700/Check.csproj --locked-mode --source D:/MahjongCodex/scratch/feed -p:NuGetAudit=false --artifacts-path scratch/tool
dotnet build tests/TASK-700/Check.csproj --artifacts-path scratch/tool --no-restore -p:NuGetAudit=false -v:q
dotnet scratch/tool/bin/Check/debug/Check.dll selftest D:/MahjongCodex/scratch/demo-v1
~~~

对照负例仅在原基线树执行，目标目录已存在 demo-v1 时跳过复制。

~~~powershell
dotnet restore dotnet/src/App/App.csproj --artifacts-path scratch/build --locked-mode --source D:/MahjongCodex/scratch/feed -p:NuGetAudit=false
dotnet build dotnet/src/App/App.csproj --artifacts-path scratch/build --no-restore -p:NuGetAudit=false -m:2 -v:q
Copy-Item -Recurse D:/MahjongCodex/scratch/demo-v1 scratch/build/bin/App/debug/
dotnet scratch/tool/bin/Check/debug/Check.dll candidate scratch/build/bin/App/debug
~~~

正式复验时将 $candidate 指向一级明确提供的可信本地离线目录，其中含 MahjongCodex.App.dll、MahjongCodex.Replay.dll、相关托管模块和 demo-v1。禁止传入第三方目录。临时夹具仅在持有该副本的测试树使用同一命令。

~~~powershell
dotnet scratch/tool/bin/Check/debug/Check.dll candidate $candidate
$LASTEXITCODE
~~~

工具在 scratch/qa700-随机标识 下创建全新副本，记录每个托管模块 SHA。只加载指定项目的程序集并调用离线方法，不启动桌面程序。检查 DemoLibrary 对照表、MatchComposition.Configure、MatchBridge.Start / Next 零基坐标和完整结束、Saved 时点、子目录文件变化、MatchJournal.Load 回调的场次与赛制、事件数、全部决策引用和四座终分。逐场重新 Configure 并查 LastCompleted，最后重开第 20 场首巡。仅在私有副本中改坏及移除首场文件。成功需退出 0、20 条 saved + reopened 和 PASS candidate 汇总，异常退出 1。请保留日志并注明候选来源。

未验证正式包、跨进程冷启动、UI 及净机行为。重开指同进程重新装配与重读记录。未触及实机、真实日志、真实推理、账号或额度。
