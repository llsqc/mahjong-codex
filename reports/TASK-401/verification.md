# TASK-401 离线验证会话与回放

## 调用和落盘

Windows x64 / .NET 10。构造 ValidationJournal(root) 会生成独立 SessionDirectory，路径为 root/session-{Guid:N}。传入本机可写目录，各级目录须能打开。仅传白名单 Sample 和由一级脱敏重绘的 PNG 或 null，调用期间不可修改输入。Append 返回本帧的中文变化事件。Finish 或 Dispose 写摘要并释放文件，可重复调用。离线调用 ValidationJournal.Replay(sessionDirectory)，按序将样本 Append(sample, null) 到另一个会话即可恢复事件跟踪，无需原始像素。示例见 SessionsRestoreStateAndPerformance。

默认 System.Text.Json，UTF-8 无 BOM，JSONL 每帧一行 LF。文件定义如下。

| 文件 | 内容 |
|---|---|
| recognition.jsonl | 逐行 Sample，Seq 在 0..999999999999 严增，Millis 非负非降并预留 2000 毫秒上界。宽高 1..32768，Dpi 1..1536，LatencyMs 非负 |
| events.jsonl | Seq、Millis、Events 中文字符串数组。跟踪牌桌出现、结算、异常与恢复、区域值变化和区域消失。同帧同类合并，不依据置信度抖动产生牌值变化 |
| performance.jsonl | Seq、Millis、LatencyMs |
| summary.json | Frames、Keys 实际关键图数、Faults 异常帧数、DurationMs 末减首、AverageLatencyMs 算术均值、MaxLatencyMs。空会话为零 |
| keyframes/{Seq:D12}.png | 首张有效安全图和有事件的有效安全图 |
| clips/{Seq:D12}.png | Issues 非空即异常，合并所有异常前后各 2000 毫秒闭区间，只存有效安全图。回溯队列上限 128 张和 32 MiB，超出淘汰最早图，可能不足两秒 |

## 约束

- 区域采用 docs/10-steam-calibration.md 的 18 个键，不重复，客户区内正尺寸框，置信度 0..1。每区最多 48 项，未知用空数组。牌值 m/p/s 0..9 与 z1..7，center、timer、buttons、score_0..3 只接受规范十进制 0..100000。
- Issues 最多 16 项。只收 no_table、uncalibrated、uncertain、invalid_frame、unknown_tile、occluded、inconsistent、missing、desync、geometry、unstable、low_confidence、unreadable、signal_lost。
- 非牌桌或 null 不写图。校验 PNG 签名、长度、块 CRC、IHDR/IDAT/IEND、RGB8 非隔行、最长边 960、4 MiB 上限、解压行长和过滤器。一级须保证 PNG 来自重绘，文件结构校验不能辨别画面来源。
- 只允许本地盘，拒绝父级穿越和重解析点，Windows 固定目录句柄，新文件不覆盖，回放拒绝硬链接。读取每行最多 64 KiB，拒绝未知或重复字段、乱序及截断。拒绝输入抛 InvalidDataException。写盘失败停写释放，文件系统异常向上传递。每帧最后写识别行，无摘要仍可重读完整行。多文件无跨文件事务，故障时可能有额外图片或副表行。Replay 仅核验识别流，其他输出由独立 QA 核对。

## 本地复现

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/local"
$env:DOTNET_CLI_HOME="$PWD/scratch/local"
New-Item -ItemType Directory -Force scratch | Out-Null
'<configuration><packageSources><clear /></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/Replay.Tests --configfile scratch/offline.config --source D:/MahjongCodex/scratch/feed --locked-mode -p:NuGetAudit=false
dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~ValidationJournalTests
~~~

SDK 10.0.405 锁定离线还原成功。首次访问用户级 NuGet 配置被拒，改用树内临时配置及进程环境。初测 4 项测试在写入时读文件导致共享冲突，调整到 Finish 后离线校验，7 项通过，新增失败及空会话后 9 通过，0 失败，0 跳过。覆盖时序、重放恢复、分离会话、中文事件、摘要、输入拒绝、脱敏格式、重叠片段、缓冲上限、文件损坏、路径穿越、目录联接、硬链接、写失败及释放。

仅使用合成数据。未测实机、真实窗口与输入、跨线装配、真实重绘器、文件符号链接、恶意并发替换、掉电或性能指标。未调用网络、真实推理、账号或全局套件。
