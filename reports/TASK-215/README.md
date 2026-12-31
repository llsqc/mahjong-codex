# TASK-215 建议与风险双卡

REVIEW，组件仅供 integration/csharp 候选集成，视觉待验。基线 10b4978，提交用 git log -1 dev/task-215 -- tasks/TASK-215.md 定位。

## 对照与接口

已读 7bf0d53 视觉规则、3980c50 的 prototypes/desktop/index.html 和 docs/17-desktop-ui.md，已用 view_image 打开 ../control/scratch/visual-v31/ 下 html-home.png、html-small.png、html-narrow.png、html-scaled.png。宽版内容宽 1140，左右 92:118、间隔 16，白卡等高。按宿主左右各 3.5% 留白换算 1050 视口断点。窄版上下排列。主牌、进张、风险行、牌河沿用共享 TileFace。

ViewSlots.Comparison 放一个 ComparisonView(DisplayCommands)，由宿主发布已按时钟校验的 DisplaySnapshot，宿主负责到期撤销。试打仅传带决策键的 TrialSelection 给 SelectTrial，返回或点首选用 ResetTrial，未改 Primary 和悬浮逻辑。列表首选优先，其余沿用合法动作顺序，默认三行，收起仍保留焦点。计数按合法动作，不合并赤牌、摸切和不同动作。无首选不借用首行风险。上对下按自家相对座位映射，默认观察立直家，无立直看对家。未知不推断。仅使用同巡有效建议比较分歧。Demo 标模拟，other 清空，决策键或场局巡、模式改变重置展开及牌河。鸣牌按已验证合法应答展示，未添加原型独立牌例或模拟操作。无公共工程请求。

## 复现

Windows x64，SDK 10.0.405，固定锁文件，测试内合成数据。从 cs-cards 执行

```powershell
$env:NUGET_PACKAGES = Join-Path (Get-Location) 'scratch/packages'
Set-Location dotnet
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task215
```

还原及构建通过。7 项通过，失败和跳过均为 0。覆盖同巡一致及分歧、相对座位与立直、选中列表外候选及首选隔离、无首选、缺失及歧义事实、过期撤销。STA 脱离窗口测量检查双卡宽约 492/632、等高和 762 宽换行，核对合成首选、进张、候选、牌河控件中的牌值及切巡收起、other 清空。初次模板事件漏显示进张，改为初始化时显式绑定后逐牌断言通过。测试运行器提示 VSTEST_ARTIFACTS_DIRECTORY 未设置，使用临时目录。

## 217 复核

构建输出 dotnet/src/Desktop/bin/Release/net10.0-windows/MahjongCodex.Desktop.dll，组件无独立启动入口。未启窗、未生成候选截图，未测真实输入、外部服务、真实推理或账号。由 217 在统一候选核对 1440×900、1120×760、窄屏、125% 下字体、牌面比例、风险柱与立直旗、长文换行、试打与首选标记、分歧展开、切家依据和播放跨巡清空。留意宿主可用宽度、主题牌面、动作条数及合成数据缺项引起的排版差异。试打与悬浮首选联动仍需实窗确认。
