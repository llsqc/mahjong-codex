# 第25批 · 长局重连与存档恢复

本地 integration/control，起点 78fc370，一级整合 e379f63。仅三条二级各自指派一名三级，均已独立复验并停工解绑。未推送。

|职责|任务及开发提交|二级验收合入|一级合入|
|---|---|---|---|
|网页接入|[606](../TASK-606/README.md) db70314|c722d0b|0fa825e|
|复盘与存档|[407](../TASK-407/verification.md) 8aebddb|676ed3c|9c91eee|
|QA 自动化|[704](../TASK-704/README.md) edcce13|af852fe|4af088e|

## 最终验收

- 仅合成、离线，无界面操作。6 个 Release 套件 479 通过，0 失败、0 跳过。Replay 73、WebFlow 184、WebMatch 69、GameState 48、WebStream 37、Scoring 68。
- 网页二级独立附加验证 20 场 140 局共 300 次恢复，含全场和当前局。存档二级跨进程验证了中断时旧检查点可读、损坏隔离、并发读取与正式 v1–3 隔离。进程中断不等于物理掉电测试。
- QA 12 例 10306 行，30 个生成器变异被拒绝。一级逐行送入便携包 Session。东风 5 局 57 次本人舍牌、半庄 9 局 112 次本人舍牌，各自连续重连四次，末局两次，分别隔离 20 条历史响应。与各自无重连对照的逐局结算、实际动作、舍牌与摸切均一致。半庄以测试时钟跨越 80 分钟，并未实际运行 80 分钟。
- 4 例完整落档且清除检查点。8 例未完成只留检查点，涵盖局中截断、重放途中截断、前缀分歧、换座。核对共 30 处恢复后的新鲜响应。4 份截断样本补齐后重建与对照一致，原检查点可读。另核对按场次导入、重复导入复用编号、导入无首显。独立进程 pending 和 rebuilt 查询与正式历史隔离，不允许静默导入。
- 常规 20 场 140 局 13826 事件，1654 次本人舍牌逐项相符，1651 次绑定模拟参考。冷开 20 场通过。30 个特殊场景 58 个检查点与 5 个流局标记通过。杠后先补牌，后补指示，分别验证先后响应、过期和冲突。保留五秒新鲜度限制，图形练习只对本巡已显示过的动作保留过期文字，切换局面或重连清除。没有实机首显数据。
- 第四轮的重连模式由合成数据复现。本次没有读取、导入或改写第四轮真实记录。未启动 Akagi、游戏、界面验证、Steam 视觉或真实 Codex 推理。

## 复验入口

在 control 树加载 ../../scratch/activate.ps1，使用 ../../scratch/feed、.NET 10 和已构建的同版候选。样本目录须为新目录。完整打包入口 migration/package/Build.ps1 的 -Task228 -Practice。模块测试需将 TASK600_LINK 指向已验证的 demo-v1 合成夹具。

~~~powershell
python -B qa/TASK-703/samples.py generate scratch/qa25-actions
python -B qa/TASK-704/samples.py generate scratch/qa25-long
python -B qa/TASK-704/samples.py check scratch/qa25-long
$feed=(Resolve-Path ../../scratch/feed).Path
$dir=(Resolve-Path scratch/Batch25-5dbd567c).Path
$env:PRACTICE_RECOVERY_TEST=(Resolve-Path scratch/qa25-long).Path
dotnet restore tests/Batch23E/CheckPractice.csproj --locked-mode --source $feed -p:NuGetAudit=false -v:q
if($LASTEXITCODE){throw 'restore'}
dotnet build tests/Batch23E/CheckPractice.csproj --no-restore -c Release "-p:CandidateDir=$dir" -v:q
if($LASTEXITCODE){throw 'build'}
$env:PRACTICE_OPERATIONS_TEST=(Resolve-Path scratch/qa25-actions).Path
$out=dotnet tests/Batch23E/bin/Release/net10.0-windows/CheckPractice.dll $dir
 $out | Where-Object {$_ -notmatch "^(hanchan|east_only)/"}
 if($LASTEXITCODE){throw 'fixture failed'}
$fixture=$out[0]
python -B tests/Batch23E/check_package.py $dir "scratch/$fixture"
if($LASTEXITCODE){throw 'cli'}
~~~

本机工作区 scratch/Batch25-5dbd567c.zip，SHA256 FC226657F0A114D4A61F0D251CD298F35E3FFCFAD93703F75C1B1E83710DE246。CRC、533 项清单与清单本身，独立解压逐文件一致。包内无会话、日志、用户路径配置或存档。

## 第五轮待确认

建议 Akagi 网页四人半庄 AI 练习桌。先核实工作区 Akagi 及本轮会话，用户明确就绪后再连接。等待“已连接，等待开局”后正常发牌，无需刻意断网。观察恢复、匹配、首显和长考，终局核对完整存档、逐局分数及检查点清理。没有发生的场景标为未验证。进程退出后检查点可读，完整日志可另行重建，不做自动跨进程续采。见[使用说明](../../docs/practice.md)。
