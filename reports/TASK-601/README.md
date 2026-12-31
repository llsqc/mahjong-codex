# TASK-601 合成牌桌分区复验

使用 Windows x64、.NET SDK 10.0.405 和现有 net10.0-windows Vision 工程。仅在内存构造合成 BGR，未启窗或访问任何真实源。分析器没有缓存，也不接收步号。无共享接口改动。

## 复验

在开发树根执行以下 PowerShell。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
New-Item -ItemType Directory -Force scratch/appdata,scratch/packages,scratch/local | Out-Null
$env:APPDATA="$PWD/scratch/appdata"
$env:LOCALAPPDATA="$PWD/scratch/local"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/Vision.Tests --configfile scratch/offline.config --locked-mode -p:NuGetAudit=false -p:TargetPlatformDisplayName=Windows
dotnet test dotnet/tests/Vision.Tests --no-restore --filter FullyQualifiedName~Validation -p:TargetPlatformDisplayName=Windows -p:NuGetAudit=false
python scripts/manage.py check
git diff --check
~~~

初次沙箱还原因 SDK 默认探测用户 Microsoft SDKs 目录失败。获准本机离线还原成功。显式给出 TargetPlatformDisplayName 后沙箱内亦可完成还原与构建测试。最后一轮定向测试 16 通过、0 失败、0 跳过，测试器报告 410 ms。该时长包括夹具和测试逻辑，不代表实机延迟。

## 结果与方法

- 960×540，0 全黑等待，1..59 为对局，60 为四人成绩。逐帧检验坐标、值域、区域唯一、摸打、剩余数、牌河总数、副露和分数。第 1 帧手牌首张 m1，摸牌 p0。第 2 帧首张 p0，牌河出现 m1。第 59 帧四个副露区域均有值。第 60 帧 Table=false、End=true，仅输出四人成绩。
- 近黑边缘采样定位有效矩形，按比例映射已校准区域，使用桌布色覆盖、深色中央面板、计分字形和有效牌面共同判桌。终局需可见 END 和完整四组计分。既有 Coordinates.Table 提供客户区物理像素坐标。分区按槽检查牌面、间隙和颜色，5×7 可见字形二值匹配，赤五同时验证红色与数字。已匹配模板给出启发式 0.95，不代表统计精度。
- 不确定的已定位区域给出空数组和置信度 0。空槽及未定位项省略。中心是剩余牌数，计分是各家分数，均为规范十进制。仅使用 no_table、geometry、invalid_frame、uncalibrated、uncertain、unknown_tile、unreadable。无原图、任意文本或文件输出。
- 复制帧并交换两张牌可见像素，读数交换。黑边偏移、75%/100%/200% 最近邻缩放、轻微亮度变化均通过。赤五改墨色被拒。抹去手牌、对家牌河、上家副露、宝牌、计分、局况分别拒识。残缺结算不报完赛。裁切、随机噪声、纯色、异常帧、步号越界和提前取消已覆盖。

## 实测依赖

当前仅校准合成布局与自绘可见字形。夹具模拟视觉变化，不作合法对局回放。未支持真实雀魂牌面、透视或朝向、按钮、计时器、任意 DPI 插值、动画稳定和完整番型。未识别实机牌值或验证跨模块落盘、重绘与性能。真实桌面图案、发光遮挡或相近字形可能造成拒识或误读。后续需一级获得单次授权并提供脱敏标注、真实区域锚点、不同主题与赤五样本，按对局独立留出验证后方可报告实机指标。
