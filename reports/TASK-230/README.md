# TASK-230 指定窗口帧源离线复验

## 范围与身份依据

实现位于 dotnet/src/Domain/ValidationNative/，保持公共验证契约不变。生产入口为无参 WindowFeed。一级负责独立就绪门，调用者必须先 Find 再将用户选定的原 Target 传回同一实例 Grab。重新 Find 会替换候选并使在途旧结果失效。未授权时不得调用真实入口。

仓库 reports/TASK-005/README.md 和 dev/task-011 的 src/vision/hand/capture.py 仅能核实进程名和 Steam 路径规则，未核实固定标题。按一级指令，仅比较调用进程环境中的 MAHJONG_VALIDATION_TITLE，缺失或无效时 Find 在系统探测前返回空。完整标题必须逐字相等，长度 1 至 510 个 UTF-16 码元，拒绝空白、首尾空格、控制符和通配符。授权改变或撤销时拒绝旧帧。没有产品名或模糊匹配兜底。标题和路径只在进程内核对，不写日志、文件或公共结果。合成测试只在自身进程设置虚构标题。

要求固定本地盘的 steamapps/common/单层目录/Jantama_MahjongSoul.exe、UnityWndClass、非拥有的可见顶层窗。GetExitCodeProcess 需为 STILL_ACTIVE，Revision 为进程创建 FILETIME。前后复查 HWND、PID、创建时间、线程、路径、标题、类名、显示器句柄和尺寸、客户区物理坐标及 DPI。使用线程级 DPI 上下文，结束时还原。跨屏、最小化、隐藏或被上层可见窗矩形覆盖时拒绝。透明覆盖层可能被保守拒绝。窗口检查与原生调用无法原子化，前后之间短暂变化仍可能无法察觉。路径与类名不提供程序签名认证。

## 帧与失败处理

PrintWindow 仅接收指定句柄，标志为 PW_CLIENTONLY 和 PW_RENDERFULLCONTENT。内存 DC 和顶向下 32 位 DIB 在原生调用返回后释放。无桌面 DC、屏幕回退、原图保存、输入或联网。单边最多 8192 像素、总量最多 16,777,216 像素。输出为独立无填充 BGR，拒绝长度错误与纯色帧。取消传播，异常或超时返回空。等待上限为一秒，进程内最多一项在途抓取。底层 PrintWindow 若不返回，工作线程及其资源需等原生调用返回才能回收，期间后续抓取直接拒绝。未强杀线程。

## 定向复跑

Windows x64，SDK 10.0.405。沙箱拒绝 NuGet 配置读取，已获准用指定离线源锁定还原。无新增外部依赖。测试工程链接本卡生产源码和共享验证契约以注入 internal 合成接口，另独立构建 Domain。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
dotnet restore dotnet/src/Domain --artifacts-path scratch/artifacts --source D:/MahjongCodex/scratch/feed --locked-mode -p:NuGetAudit=false
dotnet build dotnet/src/Domain --artifacts-path scratch/artifacts --no-restore -c Release -v:q
dotnet restore tests/TASK-230 --artifacts-path scratch/artifacts --source D:/MahjongCodex/scratch/feed --locked-mode -p:NuGetAudit=false
dotnet build tests/TASK-230 --artifacts-path scratch/artifacts --no-restore -c Release -v:q
dotnet scratch/artifacts/bin/FeedChecks/release/FeedChecks.dll
~~~

两项 Release 编译均为 0 警告、0 错误。定向测试退出码 0。

~~~text
authorization and packing PASS 25
rejected 23 discovery cases, 34 pre/post pairs
PASS 139 synthetic checks, no native API calls
~~~

139 项断言覆盖无授权零探测、候选与指定选择、撤销、伪造、身份与环境变化、负坐标、跨屏、单像素遮挡、BGR 布局、无效缓冲、故障、取消、超时、并发拒绝与恢复。

## 未测项

仅使用合成注入和纯几何运算。未调用任何窗口或进程探测 API，未测试真实 DPI、遮挡、句柄、原生资源释放、渲染性能或跨线集成。Unity 硬件加速可能导致 PrintWindow 返回黑帧、旧帧或局部画面。恒定帧已拒绝，无法保证非恒定帧时效。005 的 WGC 数据不适用于本实现。实机须一级另行确认当次授权和完整标题，核实类名及动态渲染，失败保持拒绝。
