# TASK-701 合成会话独立验收

本次只验证工具和自建会话。基线 b16d6433c1725bcde24cfeb122f1ff086df4519d，以 docs/batch23b.md、只读 ValidationContracts.cs、QA 转达的一级白名单和 401 落盘格式为准。未加载生产采集或记录器，未验证跨线候选。

## 复测

在本树根目录 Windows x64、PowerShell 7、.NET SDK 10.0.405 执行。每次 fixture 在本树 scratch 下新建一份合成会话。check 只读明确指定的、静止的合成目录，退出 0 表示通过，1 表示拒绝，2 表示参数错误。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/roaming"
$env:DOTNET_CLI_HOME="$PWD/scratch/home"
$env:NUGET_PACKAGES="$PWD/scratch/cache"
dotnet restore tests/TASK-701/Check.csproj --locked-mode --source D:/MahjongCodex/scratch/feed -p:NuGetAudit=false --artifacts-path scratch/tool
dotnet build tests/TASK-701/Check.csproj --artifacts-path scratch/tool --no-restore -p:NuGetAudit=false -v:q
$tool='scratch/tool/bin/Check/debug/Check.dll'
dotnet $tool selftest
$src=(dotnet $tool fixture | Select-Object -Last 1)
dotnet $tool check $src
$LASTEXITCODE
~~~

一级复验时仅把 $src 换成一级明确指定的本地合成会话目录。禁止传入真实采集、私人目录、网络位置或正在写入的目录。

## 结果

- 锁定离线构建 0 警告、0 错误。10 帧含 9 帧牌桌和 1 帧结算，5 张关键图、1 帧异常、5 张片段图，时长 9000 ms，平均 5.5 ms，最大与最近秩 P95 均为 10 ms。时延均为夹具给定值。首个序号为 0，异常在 4100 ms，片段含前后各 2000 ms 边界。夹具手工固定事件和图片清单，PNG 使用两个连续 IDAT。
- 23 组自测反例全部拒绝。包括重复序号、时钟倒退、重复成员、额外原图字段、区域名、坐标溢出、置信度、非法牌、异常代码、非规范积分、外部值、事件、逐帧延迟、平均值、异常计数、PNG 文本块、截断、缺关键图、缺边界片段、范围外片段、非牌桌图片、同帧不一致和 CRC 错误。
- fixture 后两次 check 退出 0，前后逐文件 SHA-256 比较无变化。额外测试分别以 scratch/../ 前缀、指向夹具的目录联接、带额外硬链接的 summary.json 和手牌值替换为合成标记，均退出 1，依次只输出 FAIL path、FAIL link、FAIL link、FAIL reading。硬链接和联接均限本树临时夹具。
- 成功检查严格 UTF-8 与 JSON 成员、区域和值、整数边界、单调时间和严格递增序号。从 recognition.jsonl 顺序回放状态变化，按事件顺序去重并核对 events.jsonl，逐帧对照 performance.jsonl，再独立核算 summary.json 六项和 P95。未调用 401 Replay，生产回放实现另验。

## 验收边界

仅接受本地固定盘、无链接的静止会话，精确清单为上述四个文件与 keyframes、clips 两个目录。文件名为 12 位序号加 .png。文本单文件最多 16 MiB，每行最多 65536 字符，每类最多 10 万行。要求本轮合成宿主在所有 Table 帧给出安全图，首张及有事件时保存关键帧。Issues 非空按帧计异常，片段取 ±2000 ms 并集，向前最多 128 张。生产方因 32 MiB 限制提前淘汰或传入空图时，目录无法证明哪些图原本存在，本工具将缺件判失败，需另核实，不能视作一般空图会话验收。

仅接受不超过 4 MiB、最长边 960、RGB8 非隔行的 PNG，校验块顺序、CRC、解压长度、滤波类型、Adler 校验与同帧一致性。只允许 IHDR、IDAT、IEND。结构验证不能证明内容确由一级重绘，也不能检测任意像素隐写或证明图像语义，仍须一级核对重绘来源。未验实机、真实推理、真实输入、界面、最终包、正式会话及并发替换文件场景。
