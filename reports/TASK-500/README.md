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

Release 构建 0 警告、0 错误。控制器测试输出 PASS 20 matches, 1498 decisions, 21 reviews, lifecycle and faults。主窗启动烟测观察到 Mahjong Codex，CloseMainWindow 后退出码 0。首版开发候选 0a303a0 SHA256 如下，已由 visual 退回，整改见文末。

- MahjongCodex.App.dll 为 C24EF1086655ED797067863823B4CE8BA2C46111C4C37874FDAE32B1561012FB
- PlaybackChecks.exe 为 BC786234F505F5EEB5304B20B4BA8D41E642879C0D34D960CCBAB9B478FA2D5F

## 行为和待验项

- 原演示按场、局、巡选择。整场开始立即读首巡，定时每两秒一次，下一局面也只走一次 Next。暂停撤下建议，继续重建当前建议。整场期关闭跳转与练习，逐巡复盘无历史行。控制器逐巡核对坐标，拒绝跳号、重复及提前结束。避免展示含剧透的标题、自由批注、巡数上限与实际动作。
- 自动验证启动重置、跨局、暂停冻结与阻止跳转、完整结束和保存提示、回到首巡复盘、最近场次、未保存、异常、提前结束、重复坐标、缺装配、错误记录、停止、关闭及原演示恢复。未运行全局套件。
- 请 visual 在相同条件核对 3980c50 的 prototypes/desktop/index.html、三页、整场按钮、窄屏、暂停与停止后的独立悬浮窗、复盘跳转和设置。候选沿用原主窗，在播放条补充整场操作，首版宽度低于 900 时操作换行。尚无截图、DPI、逐页人工复核或最终交付包证据。未测实机、真实日志、推理、账号或额度。

## visual 8e91eda 退回后复验

保留 0a303a00f9fae935c19affbedc94657f54efe5c2 原候选于 scratch/candidate-0a303a0，原报告和截图按 visual 记录留存。原版以 900 DIP 固定阈值分行，无法应对终局多出的保存提示和复盘按钮。新增的 WPF 测试在旧版 1120×760、168 DPI、半庄 06 终局重现失败，巡数位置 648.57 + 宽度 79.43 超出时间轴可见宽度 687.43 DIP。

本次按实际约束宽度测量当前操作、提示和时间轴或播放文字，为布局舍入保留两物理像素。每次同步后重新测量，宽度不变而提示变化时也能分行。复跑前述 locked restore、Release build 和 --check 命令，构建零警告、零错误。无参主窗启动为 Mahjong Codex，正常关闭退出 0。

- PASS WPF 88 layouts at 168 DPI, demo-06, 11/11 saved and unsaved。测试将 WPF 根设置为 168 DPI，调用 PanelModel.Resize 后按 1120×760、1440×900、960×720 客户区对应栏宽测量。另测 1000、1020、1040、1080 DIP 栏宽并回到 1120×760。每轮覆盖初始、无历史、播放、暂停、停止、已保存与未保存终局、两次复盘及两次重开。核对两位数巡数、按钮和提示位置、横向溢出及终局分行。无窗口布局检查不能代替真实窗口截图复核。
- PASS 20 matches, 1498 decisions, 21 reviews, lifecycle and faults。
- 新模拟候选仍在 scratch/checks/bin/Release/net10.0-windows。PlaybackChecks.exe SHA256 为 497FA8BE840E9BE885B60FA8B518AF7A505390E3299B650D4C90764BB7E675D5，PlaybackChecks.dll 为 662FA3122F7B57D40F02CB91CE8C944F85DA10A94C922B85E265B87D478D0604，MahjongCodex.App.dll 为 88AC6228C058955B44414A882DD36061660653D913E933C5B09694AFE78D169E。
- 仍待 visual 在新 SHA 上实窗核验 175% 终局、三尺寸、焦点和原型对照。125% 与正式包未验。模拟桥和权限边界不变。
