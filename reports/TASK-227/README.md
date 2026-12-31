# TASK-227 离线装配复验

dev/task-227，基线 656d53073211eb41a8122ab93f2b76d20aab455c。Windows x64、SDK 10.0.405、.NET / WPF 10.0.16。功能定向通过，视觉候选交迁移子总控复核。真实入口保持关闭。

## 复验入口

本树根运行。首次准备空 scratch 后复制冻结库，后续复跑沿用该副本。所有还原均为对应测试工程的本地锁定还原。

~~~powershell
Copy-Item ../csharp/scratch/demo-v1 scratch/ -Recurse
dotnet restore dotnet/tests/App.Tests/App.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet restore dotnet/tests/WebFlow.Tests/WebFlow.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet restore dotnet/tests/Codex.Tests/Codex.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task227 --logger 'console;verbosity=detailed'
dotnet test dotnet/tests/WebFlow.Tests -c Release --no-restore --filter FullyQualifiedName~Task226 -v:q
dotnet test dotnet/tests/Codex.Tests -c Release --no-restore --filter 'FullyQualifiedName~Task220.PipeTests.ClientTranscript|FullyQualifiedName~Task221.WarmupPipeTests' -v:q
python scripts/manage.py check
git diff --check
git diff --cached --check
~~~

分别通过 5、27、7 项，零失败零跳过。VSTest 使用私有临时目录。首轮测试出现两项 xUnit1013，改成显式接口实现。单独试筛 Task227.WarmChild 未匹配，最终按上述 Task227 全筛，确认 WarmChildToDisplayAndExit 在内。最终明细 scratch/227-result.txt。

## 接线与缺口复核

- 218、219、223、225。仅精确 --synthetic-log 进入 ShowSyntheticAsync。无参数仍启动原演示。仅程序目录下随机新建隔离目录，逐级固定普通目录，独占创建日志并以写句柄持续追加，关闭即删除文件。发现仅接受自建根，额外候选拒绝，绑定再核路径，旧 ID 不能复用。每批写前验证身份，停止取消，下一次列出等上一代写入结束才在原句柄清零。40 次首巡均验证空文件、拒绝第二写者、令牌取消、传输释放、会话清空。单测额外合成文件未改动。退出后测试与候选目录未残留 simulation-*。异常断电、构造失败或非空目录可能留下空目录或外来项，不递归删除。写入 I/O 失败关闭句柄使读取撤销，需重新启动联调。
- 220、221。生产仅进程内固定模拟 RPC，以内置 repeat 首摸的 a2、ukeire.a2 返回确定性分歧。所有握手和检查均为内存合成回包。没有外部进程入口、用户路径、账号或额度调用。测试另用本机固定 SDK Roslyn 编译 tests/TASK-227/Peer.cs 和同一模拟器，独立子进程经 StdioTransport、预热、日志、Flow、预算至 ISessionDisplay，一次连接，要求预热及本巡两次模拟检查，仅一次 turn。停读后等待 DisposeAsync，独立句柄确认退出。另复验 220 成功、断管、坏响应及 221 预热退出与取消。候选不带测试工具。
- 222、224、226。按 [226 清单](../TASK-226/README.md) 重跑双赛制 16 场 113 局连续流及故障，110 个匹配、3 个缺按钮静默。按原断言合计 146 模拟调用、12 取消、134 次新建议、旧建议零。覆盖 499/500、3500/5000 ms 边界、早到、重送、换档、坏行、乱序、重复摸牌、积压和晚回。此项统计到 Flow。227 另验 40 个首巡各一次请求及第二轮新键、旧键撤销、合法动作、同键参考、原截止内展示。系统单调时钟同源。未重算 222 全部支付、策略缓存或防守质量。内置例每约 5.7 秒重新演示首摸、摸切与结束，不生成真实完整比赛。
- 097、114、121。冻结库经 DemoLibrary、ReplayIndex、Simulation 和正式 DemoController 复跑 20 场、140 局、1498 窗口。逐窗验证离线来源、动作合法性、注释序号、向听、进张合计和三家风险。另验导航、播放暂停。合成请求只含契约八字段，未带 annotations 或日志名。两模式不共享状态。未重新执行 121 归档还原工具、097 跨语言性能工具或 114 压力分层。以 114 最近秩诊断，真实上线、分层质量、实战时限均未知。未验证手动逐巡、视觉采集、真实 worker 或 CLI，旧暂停项维持。复盘缺已核验动作和完整耗时仍显示未记录，未补造。228 负责包清单、配置回退和最终复验。

| App.Tests 内置模拟 | 样本 | P50 ms | P95 ms | 最大 ms | 首巡失败 |
|---|---:|---:|---:|---:|---:|
| 冷连接 | 20 | 71.60 | 81.93 | 82.43 | 0 |
| 主动预热 | 20 | 124.23 | 129.26 | 146.91 | 0 |

每组东风半庄各十次，同进程独立代。冷组启动时未连接，暖组等待模拟 model/list 处理后再开始写入。从调用写入到观察展示接收端主建议，含 50 ms 读周期和 5 ms 等待采样，不含列出、绑定、预热准备和窗口绘制。暖组较慢，写入相对读周期的时点不同，未证明加速。全库加载至首个控制器快照单次 5498.23 ms，仍有启动等待。无长期句柄曲线或服务分位结论。

## 实窗与复现

本地 scratch/offline/MahjongCodex.App.exe，无参或 --synthetic-log。只用本树 scratch/build.ps1 offline 和 scratch/local.targets 生成独立 Release 候选，重建需改用新目录名。初次普通 build 未应用私有宿主搜索策略，CheckBinaries 拒绝。修正为临时 targets 导入 ../migration/package/Portable.targets，在 App 的 Build 后显式调用 SDK CreateAppHost，传入 AppHostSourcePath、目标 exe、App DLL、IntermediateAssembly、WindowsGraphicalUserInterface=true、DotNetSearchLocations=$(AppHostDotNetSearch) 和 AppRelativeDotNet=$(AppHostRelativeDotNet)。不执行额外还原或发布。

~~~powershell
dotnet build dotnet/src/App -c Release --no-restore -p:IntermediateOutputPath=obj/offline/ -p:DebugType=None -p:DebugSymbols=false -p:PlatformTarget=x64 -p:UseAppHost=true "-p:CustomAfterMicrosoftCommonTargets=$PWD/scratch/local.targets" -o scratch/offline -v:q
~~~

复用 migration/package/CheckBinaries.ps1 校验，按 runtime-10.0.16.sha256 逐项复制核验私有运行时，复制本树 demo-v1 和 portable.flag。构建目录含附加模块 deps 文件，未制 ZIP。App.exe SHA256 为 DA29A19421BECCF43724FE1F214EAC8E2DF7D6DE3779D2BF6013B00C11E43268，App.dll 为 40B04B5D1D3F9ABDD687DC434197B096AB9F0BD38C8C2CB9B6A1A36F0527244F。

3980c50 的 prototypes/desktop/index.html 对本树无差异。参考 ../control/scratch/visual-v31/html-*-150.png。scratch/ui.ps1 和 window.ps1 限本候选路径、PID、可见目标客户区 PrintWindow。仅截项目窗口。原图在 scratch/screens/，scratch/compare.png、floats.png 仅作并排浏览。实际 144 DPI，150%。最终演示 PID 142952、联调 87652 均退出 0。早期脚本误判零句柄，218920 按路径核对后正常关闭。其余中间实例 80804、135756、147312、177704、150308、95832、152280、180932、112232、65000 均退出 0。UIA 未枚举选择栏按钮，改用前台和命中窗口均验证后的目标点击、窗口按键。未更改其他应用。

| 截图名 | 客户区像素 | 人工复核与差异 |
|---|---|---|
| home、history、settings | 2160×1350 | 1440×900 DIP 三页和绿色导航对应，默认对局助手，牌面、分隔摸牌、金色首选、建议和风险双栏可读。217 的播放栏和完整进张增加高度，牌河及细节需滚动。复盘多当前牌和逐巡说明，设置保留离线提示。 |
| small、narrow | 1680×1140、1230×1275 | 1120×760 仍双栏，820×850 导航换行、单列，未见牌面重叠。 |
| step、pause | 2160×1350 | 切第 2 场第 2 局，下一巡到 2/12，进度调整和播放后暂停在 7/12，首选、手牌及风险更新。 |
| float、other、call | 600×898、281×64、600×222 | 分歧自动展开，进张与依据比原型长。他巡收为状态，鸣牌显示过和原因。原型浮窗嵌在整页图，候选为独立窗口。 |
| initial、listed、synthetic、stopped、hanchan、repeat、live-history、live-settings | 2160×1350 | 初始无自动选择，东风联调有模拟标记，停止后无牌与建议，重列改半庄，新一轮可见。复盘未记录动作，偏好只含布局、透明度及快捷键。键盘切页可见焦点虚线。 |
| synthetic-float、compact | 600×883、473×346 | 同巡打二万与五万分歧，V 收紧，紧凑末字换行仍可读。Esc、H 已发窗口按键，未单独截隐藏态。 |

未实测 125% 缩放、物理快捷键、真实跨应用失焦与穿透。普通无分歧自动紧凑、立直独立状态沿用 225 证据，本次实窗核对分歧及手动收紧。选择栏 UIA 可访问性待协调。无卡内功能阻塞。视觉尚待子总控和最终包复核，不能据此关闭整体验收。
