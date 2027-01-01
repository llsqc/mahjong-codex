# 第 23 批第五阶段 · Akagi 网页离线验收

本地 integration/control 于 a75514e 完成程序整合。网页接入二级合入 [TASK-602](../TASK-602/README.md) b5700be，复盘二级合入 [TASK-403](../TASK-403/verification.md) 217c9a4。各一名三级，均已解除本机绑定，保留工作树。一级复核最终程序集及便携包。

## 使用与边界

见[练习工具](../../docs/practice.md)。独立窗口只绑定当次明确指定的单个本地文件。仅对追加的新对局解析并呈现匹配的 Akagi 参考，无模型请求。局面由日志重建，失同步时停止。真实文件权限、版本兼容、实际可见延迟、完整率及双赛制实机验证待测。没有调用旧观察器或打开游戏。未执行真实连接交互。Steam 和真实 Codex 联合推理暂停。旧 078 的历史实测数据不等于本版结果。

## 离线证据

- Windows x64、.NET 10 Release。WebStream 37、Replay 54、WebFlow 146、WebMatch 48 项通过，最终 285 项无失败无跳过。首次 WebStream 缺联接环境变量跳过一项，指向 TASK-600 既有合成联接夹具重跑全套通过。
- Batch23E-30f31b80.zip 的 SHA-256 为 D5957FFE924F141CB96B46A4C9F6E7686BE44DF61C213FEFFDCDA181A28C6E5A。清单、CRC、大小写重名、交付解压副本全部字节通过，共 534 文件，含 479 个运行时及许可文件。无会话、存档和真实数据。旧 228、首轮和第四阶段 ZIP 哈希未变。
- CheckPractice 对包内程序集测试，20 场（东风、半庄各 10 场）共 140 局、13826 个事件。对照 1654 次本人舍牌，全部牌值、摸切标志和局序一致。1494 条具有匹配的合成参考。测试用实际摸后舍牌构造模拟响应，首场首巡专门注入与实打不同的参考。未模拟所有窗口，不得解释为实机命中率。验证旧半行、迟到撤销、合法与非法路径、替换、截断、损坏、提前终局、不重复保存。
- 从干净副本隔离系统 PATH 和 DOTNET_ROOT 后运行包内 Practice.exe，命令行不能直接开启连接。跨进程重开 20 场，逐项核对条数，分歧查询、无效编号拒绝及存档字节不变通过。第四阶段 History.exe 独立回归 20 场、1498 巡通过。复盘仅含本人舍牌与匹配的舍牌参考，不记录其他玩家手牌和原始日志。

## 复现

总控树下使用已激活的本地 SDK、合成 demo-v1 和离线 feed，指定未使用的包名。测试工具只接受本地可信构建。首次运行输出 practice- 开头的合成目录名，填至下方 $fixture。

~~~powershell
pwsh -NoProfile -File migration/package/Build.ps1 -Name $name -Task228 -Practice -Feed $feed -DotNetHome $env:DOTNET_ROOT
$dir = (Resolve-Path "scratch/$name").Path
dotnet restore tests/Batch23E/CheckPractice.csproj --locked-mode --source $feed -p:NuGetAudit=false
dotnet build tests/Batch23E/CheckPractice.csproj --no-restore -c Release "-p:CandidateDir=$dir"
dotnet tests/Batch23E/bin/Release/net10.0-windows/CheckPractice.dll $dir
python -B tests/Batch23E/check_package.py $dir "scratch/$fixture"
~~~
