# TASK-005 窗口级捕获验证

Windows x64 10.0.26100，Python 3.13.3，NumPy 2.3.2。本机已有 NumPy，其余依赖仅装在忽略的 scratch/lib。以下命令在 capture 工作树 PowerShell 执行。交互探针需在可枚举窗口的桌面运行。受限沙箱中 EnumWindows 返回失败（OSError: enum），切到交互桌面后完成探针。没有保存或上传图像。

```powershell
python -m pip install --target scratch/lib --only-binary=:all: numpy==2.3.2 windows-capture==2.0.1 opencv-python==5.1.0.95
$env:PYTHONPATH='.;scratch/lib'
python -m unittest discover -s tests/TASK-005 -v
python tests/TASK-005/probe.py
```

## 合成与隔离单测

10/10 OK。网页测试另覆盖两种局部读取的坐标换算，以及非全屏时拒绝启动全屏 WGC 探针。新增 WindowSource 最小化和遮挡期间跳过采集、同一实例恢复的回归测试。NumPy 数组、确定时钟和替换的窗口状态用于验证负坐标、独立 BGR 副本、96→192 DPI 缩放、黑帧、越界、丢失与恢复、序号、结束、关闭、句柄复用拒绝、空选择拒绝、遮挡相交和采集中几何变化。无效帧不输出像素。ReplaySource 读取 Sample 可迭代对象，和 WindowSource 共用 read()/close()。

## 真实 Windows API，自建合成内容窗口

交互探针仅选本进程指定标题的 Tk 窗口。实测 144 DPI。白底客户区内放置 RGB #123456 色块，整块逐像素比对 BGR (86,52,18)。每次 read 新建并关闭 WGC 会话，耗时含检查、首次导入和会话开销。以下是最后一轮单次观测。

|动作|预期及实际一致|read 毫秒|
|---|---|---:|
|首次 320×200|160×100 全匹配|283.92|
|重复|160×100 全匹配|178.36|
|部分遮挡|occluded，无像素|1.10|
|移除遮挡|160×100 全匹配|188.89|
|最小化|minimized，无像素|0.07|
|还原、移动并扩大到 480×300|240×150 全匹配|189.62|
|销毁|lost，无像素|0.06|

## Steam 真实窗口复测（基线 e0852f8）

同上环境，宿主交互桌面。按 Steam 安装路径、Jantama_MahjongSoul 进程和唯一主窗口核对 PID、HWND、线程。初始最小化窗口不会出现在 windows() 中，使用进程主句柄核对。未读取其他窗口图像，未保存或上传像素。未人工确认游戏处于对局还是大厅，以下只验证窗口捕获。

|检查|实际结果|
|---|---|
|最小化后还原|初始每秒轮询一次，58 次 minimized 均无像素。同一实例第 59 次有效，1536×864、144 DPI，该次 read 307.25 ms|
|独立进程连续读取|30/30 有效。首帧 295.40 ms。后 29 次最小 196.78、中位 199.69、P95 203.36、最大 213.72 ms|
|裁切|客户区 1536×864，中心选区相对左上 (384,216)，768×432。通过 ClientToScreen、GetClientRect 和 GetDpiForWindow 复核位置、尺寸和 DPI|
|遮挡后恢复|65 秒观察，每次读取后等 250 ms。第 1–71 次 occluded 且无像素，第 72–176 次均有效，恢复后尺寸和 DPI 一致。未确认遮挡物种类或覆盖比例|
|显示器|两块显示器有效 DPI 均为 144。未改变系统缩放，未验证跨屏移动或不同 DPI 切换|

连续读取检查序号、非递减时间、独立 uint8 三通道数组、非黑及非恒定值。P95 取升序第 ceil(0.95×29) 项。计时只包围 read，含每帧 WGC 会话开销，不含后续断言。中心裁切为单独一帧，未做动态内容逐像素比对。恢复读耗时不等于用户还原至首帧的延迟。最小化和遮挡使用同一目标各自独立轮询，监测逻辑已整理为 live.py，另以 --monitor --wait 3 复测 7/7 有效。

复现时仅使用已核对的 Steam 游戏窗口。先保持无遮挡，再分轮从最小化、遮挡状态开始监测，手动还原或移开遮挡。

```powershell
$env:PYTHONPATH='.;scratch/lib'
$game = Get-Process -Name Jantama_MahjongSoul
$game | Select-Object Id,MainWindowHandle,ProcessName
if (@($game).Count -ne 1 -or !$game.MainWindowHandle -or $game.Path -notmatch 'steamapps') { throw 'Verify Steam window' }
python tests/TASK-005/live.py $game.Id $game.MainWindowHandle --count 30 --wait 45
python tests/TASK-005/live.py $game.Id $game.MainWindowHandle --monitor --wait 65
```

## Chrome 网页端探索（按用户要求暂缓）

独立测试基线 3ce3b54。Chrome 唯一匹配窗口，144 DPI，渲染子窗口 1575×892。用户确认中央 960×540 为游戏区。仅对此区域使用 GDI BitBlt，未调用桌面、整窗或网页 WGC 采集。初始几何检查因渲染区底边超出客户区 1 px 拒绝读取，改为验证实际选区完整落在两个区域内。

|源及相对物理坐标|预期|实际|
|---|---|---|
|渲染子窗口 (307,176)|有效游戏帧|首帧 black，11.00 ms，无输出像素|
|Chrome 客户区 (307,306)|有效游戏帧|首帧 black，6.03 ms，无输出像素|

两次读到黑帧即停止，耗时不能作为有效采样性能。未确定黑帧原因，未验证网页 WGC、重复采样、最小化或遮挡恢复。用户暂缓网页端后停止，未保存或上传原图。测试专用 web.py 保留复现入口。以下命令仅供未来重新授权并核对目标、尺寸及游戏边界后使用，变量为当时重新确认的进程、窗口和渲染子窗口编号。

```powershell
$env:PYTHONPATH='.;scratch/lib'
python tests/TASK-005/web.py $browserPid $browserHwnd $rendererHwnd 1575 892 9 child
python tests/TASK-005/web.py $browserPid $browserHwnd $rendererHwnd 1575 892 9 client
```

## 评审范围及未测项

按用户要求转 REVIEW，网页端暂缓。Steam 验证限 144 DPI，两屏相同，跨缩放未测。未关闭用户窗口，真实关闭与重选未测。自建窗口和合成测试单列。网页探针的 fullscreen 模式未实测，仅适用于用户明确确认整个窗口都是游戏的情形。窗口化浏览器只授权局部时不可使用常规 WGC CLI。

## 限制

- 只向 WGC 提交明确 HWND。WGC 映射整个目标窗口，回调只复制选区。无桌面回退。前后核验 HWND、PID、线程、标题和几何；丢窗或身份变化后需要重选。同进程线程复用同标题同句柄、同标题切页及检查间瞬变仍可能无法识别。
- 用窗口 Z 序与矩形保守判断遮挡，透明层可能误报。网页按初始客户区比例缩放，浏览器工具栏、缩放或布局变化应暂停重校。DPI 取 GetDpiForWindow，非 DPI 感知应用的返回值需另核实。
- 黑帧阈值为区域通道最大值 ≤3。等待首帧默认 1 秒，未限制驱动启动或停止耗时。captured_ms 是读帧完成时的单调毫秒，rect 为屏幕物理坐标；定位失败时使用零矩形、DPI 0。reason 为本地诊断扩展。
