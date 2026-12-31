# TASK-211 对局助手主页候选

REVIEW，视觉待验。基线 10b4978，Windows x64、SDK 10.0.405、WPF net10.0-windows。构建输出 dotnet/src/Desktop/bin/Release/net10.0-windows/MahjongCodex.Desktop.dll。该组件无独立可运行入口，217 负责装配候选程序并记录实际 EXE 路径。

## 功能与数据
- 默认首个 TabItem 对局助手。MainPanelWindow(ViewSlots, DisplayCommands)、Present 和旧模型接口保留，ShowAssistant() 在 UI 线程切回首项。复盘返回由宿主响应 home 后调用。Playback 单实例在顶栏下方，设置隐藏。History、Preferences 插槽承载各自页内容。
- DemoCommand 收 self、other、call、play、overlay、next。Mode 控制分段选中。场局巡进度仅由 Playback 提供，工具栏按定稿保留轮转和下一局面。合成模式隐藏真实源控制，明确模拟、未知耗时。当前契约无浮窗开关状态，按钮保持中性文字，V 标识沿用原型，需 217 核对宿主快捷键。
- 首页根据已校验快照绘制局况、持点、自风、摸牌和风险摘要。同分无排名依据标未知。仅取首选同动作打点。相同牌按摸切、手切区分。试打走 SelectTrial / ResetTrial，保留合法动作列表和原首选。Comparison 接管完整双栏。对手回合清除旧建议；鸣牌独立显示已证实的来牌、应答、理由和可用试打，无凭据时不补造吃碰杠练习。宿主须逐巡提供 At(now) 快照并同步各子视图。
- 决策过程显示已提供的说明，底部标明合成状态。无模拟响应模式接口，未添加无效选择器。未改公共契约、工程和锁文件。

## 复现与结果
从 cs-home 进入 dotnet 后执行以下 PowerShell 命令。
~~~powershell
$env:NUGET_PACKAGES = Join-Path (Split-Path $PWD -Parent) 'scratch/packages'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task211
~~~
离线还原成功。仅人工构造状态和 XAML 结构检查，预期与实际相符，8 通过、0 失败、0 跳过。覆盖首选与试打同牌分离、未知打点、对手与鸣牌切换、断连、合法应答到期、三种逻辑宽度、导航插槽和参数。VSTest 提示使用用户临时目录。未运行其他套件、实机、真实日志、网络、推理、账号、额度或发布。

## 对照与 217 待验
已读 7bf0d53 的 AGENTS.md、工作流末节及 3980c50 的 prototypes/desktop/index.html 和 docs/17-desktop-ui.md（开发树缺该文档）。通过 view_image 打开相邻 control/scratch/visual-v31 下 html-home、history、settings、compact、detail、call、other、small、narrow、scaled 十张 PNG。未启动窗口，无候选截图或复验图。

- 1440×900 目标白栏 64、版心 1140、牌桌 234 DIP，80×40 波纹、金色首选上移、摸牌分隔。215 提供 492/632 双卡和 16 间距。实际纵向位置受 216 常驻控制条高度影响。检查滚动条居中、焦点、底部可达性。
- 1120×760 版心约 1042、牌桌约 226；820 宽时导航换行、牌桌约 204，检查摘要折行和双栏堆叠。125% 以实际客户区和系统缩放复验。210 的 54×76 牌面尚未集成，需实测缩放、金蓝边和图形。
- 217 同条件仅截目标窗口，比较三页、20 场切换、回放步进与暂停、home 回跳、浮窗与手牌同步、鸣牌和撤销。记录差异、修复后复拍。编译与模型测试不能证明视觉通过。
