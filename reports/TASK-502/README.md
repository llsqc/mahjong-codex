# TASK-502 练习牌面开发验证

开发树 desktop502，基线 2e8d966。按 docs/batch23i.md 提供 MahjongCodex.Desktop.Practice.PracticeBoard 与 BoardFrame。上方为模式、状态、场况及积分，动作与宝牌指示居中，下方手牌与摸入分隔。金色上标、珊瑚色下标可以同时落在一张牌上。每次 Present 复制手牌和指示牌，索引越界不显示标记。调用方在撤销建议时传 SuggestedIndex=-1，独立保留复盘 PlayedIndex。状态字符串仅供显示。

牌面由 WPF DrawingContext 绘制，筒子用多层同心纹，索子用竹节和一索孔雀，字牌与万子将系统字体转为轮廓后按墨迹范围缩放。赤五使用红色主体和角点。不读取外部字体或图像。牌面缓存限单一控件，静态画刷由 Ink.Paint 冻结，渐变与箭头几何按实例隔离。

## 复现与视觉候选

在 D:/MahjongCodex/.worktrees/desktop502 根执行。仅自建合成窗，--render 的输出目录指定本树 scratch 下的新目录。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
dotnet restore tests/TASK-502/PracticeHost.csproj --source D:/MahjongCodex/scratch/feed --locked-mode -p:NuGetAudit=false
dotnet build tests/TASK-502/PracticeHost.csproj --no-restore -c Release -m:2 -v:q
$out = "scratch/practice/bin/Release/net10.0-windows"
dotnet "$out/PracticeHost.dll" --check
dotnet "$out/PracticeHost.dll" --reopen
dotnet "$out/PracticeHost.dll" --render scratch/previews
& "$out/PracticeHost.exe"
~~~

最后一行是供视觉复核的交互入口。无参为 840×360，左右切换 0–9 场景，上下切换牌面尺寸。--render 在 96 DPI 离屏绘制 board-宽度-场景.png 共 30 张。0 复盘分歧，1 练习建议摸切，2 同牌双标，3 无参考保留实际，4 过期撤销，5 空手，6 历史恢复与万子风牌，7 筒子及三元牌，8 索子短手，9 碰。全是合成快照。

- Release 构建 0 警告、0 错误。--check 输出 PASS 126 checks, 37 faces, 10 frames, 3 sizes, 2 STA reopens。覆盖 620×266、840×360、1100×472，全牌种互异、无效索引、摸入分隔、两色标记、复用与新控件逐像素一致。首次严格 Alpha=255 断言失败，逐帧核对仅出现 254 和 255，改为容许 WPF 合成舍入一阶后复跑通过。
- --reopen 输出 PASS 2 sequential STA windows, 10 frames each。第一个 STA 自建窗口渲染十帧、关闭、关闭 Dispatcher、结束线程后才启动第二个 STA 重开。另在 --check 中校验两次新 STA 离屏逐像素一致。
- SHA-256 PracticeHost.exe 276CE06FEB4D9D5DBA1C0583508EEEBE8EC8D5A440F997F2C7565A753E24712E
- SHA-256 PracticeHost.dll 951A85355D5853F159F9F66E8BF1E82A7781CC378A9CC490AF6914FAB0E305CF
- SHA-256 MahjongCodex.Desktop.dll FD3B989973C353B4DD724F170D322162BAE77C2D5B2C4682BC994F362B59169E

已抽查本地离屏图，待 visual 独立实窗复核与一级装配。未做系统多 DPI、顶层导航、计时、真实数据、实机、推理及交付包验证。禁止把测试宿主作为正式版。
