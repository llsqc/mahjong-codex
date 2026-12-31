# TASK-501 独立验证中心

开发树 desktop501，基线 db0d642。生产入口 MahjongCodex.Desktop.ValidationWindow(IControl control) 仅消费控制器的状态和安全重绘图。复用 V31 颜色、卡片、按钮与键盘焦点样式。上部选择目标和自动显示客户区、位置、显示器及缩放。中部显示状态、统计和可切换的脱敏图。底部事件可滚动，控制栏固定。原首页和导航不变。

## 重现

在 D:/MahjongCodex/.worktrees/desktop501 下使用 .NET 10.0.405 x64 和本地源。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
dotnet restore tests/TASK-501/ValidationHost.csproj --locked-mode --source D:/MahjongCodex/scratch/feed -p:NuGetAudit=false
dotnet build tests/TASK-501/ValidationHost.csproj --no-restore -c Release -m:2 -v:q
$exe = "./scratch/validation/bin/Release/net10.0-windows/ValidationHost.exe"
& $exe --check
& $exe --running
~~~

Release 零警告零错误。--check 显示本测试自己的合成 WPF 窗，程序内驱动控件，PASS 64 checks, 4 sizes, synthetic only。测试全程不发出键鼠输入、不枚举真实目标。检查四种窗口尺寸 660×540、960×720、1120×760、1440×900 DIP 的控件边界、两目标切换、环境、命令下标、后台通知、暂停、恢复、停止、紧急停止、异常恢复、授权标签（仅假状态）、区域裁切、坏 PNG、非法矩形、延迟通知、关闭退订和释放。最初的裁切断言忽略 1280 到 800 缩放时两边向外取整，已核算手牌左上角与右下角修正为 505×67 并复跑。开发期用自建窗可视树生成本地预览 scratch/preview660.png、preview960.png、preview1120.png、preview1440.png，供排查布局，不能替代 visual 同版独立实窗复验。

## 视觉候选

点加载环境后无参启动为已就绪，支持 --idle、--running、--paused、--waiting、--fault 五个入口。--idle 点检测目标，切换两项后开始验证，切换完整画面、手牌、摸牌、局况、本人牌河，暂停、恢复、停止，再开始并紧急停止。--fault 可重新检测。均为固定合成快照，无实际采集，时间和统计仅为示例。程序内控件名为 Targets、Regions、Preview、Events、SourceText、Message、PhaseText、EnvironmentText、Detect、Start、Pause、Resume、Stop、Emergency。长说明提供悬停全文。核对 SHA-256 如下。

- ValidationHost.exe B857F5ABFA57DAE20A0D664257B9FB31C395317D8DF3C5FFC0ED1BE8357D7877
- ValidationHost.dll 1431827699B0713BCB7E5C7F449667421FA1A2B1E1C997EB52E1AC1FF0F635DB
- MahjongCodex.Desktop.dll D627CA91C9CD8831CC4CFA08F4C8FF36F3B7823904E826E426A46BB3FDA6AD82

## 接口与边界

Changed 作为通知，UI 合并刷新后重读 Current，控制器须先发布最新状态再通知。Start 传零基下标，Ready、Stopped 且存在目标才可开始。由控制器负责授权、候选身份复核、异常脱敏与存档。Activity 仅允许 Running 和 Paused 显示 PreviewPng，按目标客户区物理坐标映射整幅安全重绘图，坏图或无效区域留空。关闭时退订并调用 Dispose。无真实源适配、网络、账号、推理或系统输入。独立视觉、跨模块运行、实机性能、真实 DPI 组合及正式交付均未验。
