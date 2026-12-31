# TASK-210 牌面矢量与主题

REVIEW，组件仅供路线候选集成，**视觉待验**。基线 10b4978。按 7bf0d53 的 AGENTS、工作流末节及 docs/17-desktop-ui.md（开发树未带该文档）执行，样式来源为 3980c50 的 prototypes/desktop/index.html。

## 接口与视觉取值

- TileFace 的 Tile、Mark 依赖属性、TileMark、TileLabel.Describe、工具提示与自动化名称保留。原生 54×76 DIP，可用外部 Viewbox Uniform 整体缩放。正面高 54 / .736，图案在 94% 区域等比绘制，使用 HTML 的 60×80 坐标、点位、色序、八九缩放和文字基线。冻结后按牌码共用。未知牌显示问号。
- 牌面按原型使用楷体粗体及宋体回退。任务卡扩展包括幺鸡矢量鸟（原函数一索是单条）、红五全红、東以外六字牌南西北白發中。简体读名不变。
- 象牙渐变、双层底边及阴影。首选上移 13%、金框和三角，候选上移 9%、蓝框和对比文字。沿用原 V31.Gold、Blue 供既有消费者使用，牌面使用 CSS 的 #FFCF70 和 #86DEEC。标记与阴影可超出布局盒，外层应留顶部约 28 DIP 和底部阴影空间（随缩放变化），避免裁剪。牌桌之外无标记用 None。
- 保留原 16 个主题键。标题、分组、正文、辅助文字为 29、19、15、13 DIP。白卡圆角 16、水平和垂直内距 21、19。V31.Button 为绿色主按钮，新增 V31.SecondaryButton 为白底按钮。页面自有样式、窄屏间距及播放控件交给对应页面。

## 离线验证

Windows x64，SDK 10.0.405，net10.0-windows，锁文件沿用。cs-art 的 dotnet 目录执行

```powershell
$env:NUGET_PACKAGES="D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-art/scratch/packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task210
```

锁定还原成功，Release 构建成功。合成 37 牌和未知态，无窗口 STA 测试 4/4 通过。检查冻结图形、名称唯一性、字形数量、筒索数量和缩放、红五筒索着色、七筒点位及色序、标记切换复位、半尺寸测量、资源字典和两种按钮模板。测试开发时改为递归统计 WPF 嵌套字形，并用 Application.LoadComponent 加载本地 BAML，解决测试宿主中相对 URI 解析失败。VSTest 提示未设置 ARTIFACTS_DIRECTORY，使用默认临时目录。

## TASK-217 复核

已用 view_image 打开 ../control/scratch/visual-v31/ 下全部十张 html-*.png。仅查看原型，未启动应用或生成候选截图。

- home、detail、other 对照桌面 64 左右牌宽、摸牌分隔、普通牌阴影、首选抬升及撤销。另用合成状态核对候选、幺鸡、红五和其余字牌。
- compact、detail、call 对照 35/48 建议牌、22 小牌及吃牌组合。home 对照 24 候选、25 进张、26 牌河。当前共用同一立体牌缩放，未按每类小牌独立调整 CSS 阴影和描边。
- settings、history 对照白卡、边框、字号和按钮。small、narrow、scaled 结合 1440×900、1120×760、820 窄屏和 125% 检查裁切、字形回退、焦点、标记以及阴影。WPF 与浏览器字体和阴影栅格化差异待并排确认。
- 未做真实源、推理、全局测试或发布。由迁移子总控在 217 对集成候选统一实窗复验。
