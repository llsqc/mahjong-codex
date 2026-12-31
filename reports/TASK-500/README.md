# TASK-500 离线功能复验

本树 dev/task-500，.NET SDK 10.0.405，Windows x64，冻结 demo-v1。测试工程通过项目引用构建 App，模拟 IMatchRun 和最近场次。测试启动器不进入生产项目。只在本进程保留最近记录，关闭后清空。未装配 MatchBridge 的 App 仍可用原演示，点击整场会显示服务未就绪。正式游标、校验和持久化由一级装配后另验。

## 复现

在 desktop500 根执行以下命令。首次准备候选时复制冻结库并创建便携标记。现有候选已准备好，可点加载环境后直接无参数启动。复验时请勿同时改写正在使用的候选目录。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
dotnet restore tests/TASK-500/PlaybackChecks.csproj --locked-mode -s D:/MahjongCodex/scratch/feed -p:NuGetAudit=false
dotnet build tests/TASK-500/PlaybackChecks.csproj -c Release --no-restore -p:NuGetAudit=false -m:2 -v:q
$out = "scratch/checks/bin/Release/net10.0-windows"
& "$out/PlaybackChecks.exe" --check D:/MahjongCodex/scratch/demo-v1
if (!(Test-Path "$out/demo-v1")) { Copy-Item -LiteralPath D:/MahjongCodex/scratch/demo-v1 -Destination $out -Recurse }
if (!(Test-Path "$out/portable.flag")) { New-Item -ItemType File "$out/portable.flag" }
& "$out/PlaybackChecks.exe"
~~~

Release 构建 0 警告、0 错误。控制器测试输出 PASS 20 matches, 1498 decisions, 21 reviews, lifecycle and faults。主窗启动烟测观察到 Mahjong Codex，CloseMainWindow 后退出码 0。最终开发候选 SHA256 如下。

- MahjongCodex.App.dll 为 C24EF1086655ED797067863823B4CE8BA2C46111C4C37874FDAE32B1561012FB
- PlaybackChecks.exe 为 BC786234F505F5EEB5304B20B4BA8D41E642879C0D34D960CCBAB9B478FA2D5F

## 行为和待验项

- 原演示按场、局、巡选择。整场开始立即读首巡，定时每两秒一次，下一局面也只走一次 Next。暂停撤下建议，继续重建当前建议。整场期关闭跳转与练习，逐巡复盘无历史行。控制器逐巡核对坐标，拒绝跳号、重复及提前结束。避免展示含剧透的标题、自由批注、巡数上限与实际动作。
- 自动验证启动重置、跨局、暂停冻结与阻止跳转、完整结束和保存提示、回到首巡复盘、最近场次、未保存、异常、提前结束、重复坐标、缺装配、错误记录、停止、关闭及原演示恢复。未运行全局套件。
- 请 visual 在相同条件核对 3980c50 的 prototypes/desktop/index.html、三页、整场按钮、窄屏、暂停与停止后的独立悬浮窗、复盘跳转和设置。候选沿用原主窗，在播放条补充整场操作，宽度低于 900 时操作换行。尚无截图、DPI、逐页人工复核或最终交付包证据。未测实机、真实日志、推理、账号或额度。
