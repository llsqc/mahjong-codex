# TASK-095 捕获和视觉边界 · REVIEW

dev/task-095，cs-vision，起点 677a114。Windows x64，SDK 10.0.405，net10.0-windows，xUnit 2.9.3，Test SDK 17.14.1。沿用 081 的 IFrameSource、Frame、PixelRect、Observation、IClock 和 082 的 ManualClock、ParityAssert。公共工程、依赖和锁文件未改。

## 复验

在 cs-vision 根目录执行。还原源只读，本树 scratch/packages 写缓存。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Vision.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Vision.Tests --no-restore -c Release
dotnet test tests/Vision.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原 4 个工程成功。最终两次均 30/30，失败 0，跳过 0，无编译警告。VSTest 提示 VSTEST_ARTIFACTS_DIRECTORY 未设置，沿用私有临时目录。初跑 25/26，稳定刷新测试对 ImmutableArray 选用了容器相等重载，改为逐项顺序断言后通过，期望内容未改。后续补充 4 项。

## 合成证据

a505fbf 到 677a114 的 src/capture、src/vision/regions 无差异。静态对照 table_rect、WindowSource、Source 和 SteamRegions，人工推导尺寸期望。未运行旧 Python 005/010 图像测试，未加载 080 牌局或日志样本。仅用 082 对照 1 组坐标数组及手动时钟，未做跨语言执行比对。下列已测项无未解释差异。

| 组 | 项数 | 实际 |
|---|---:|---|
| RegionsTests 几何 | 6 | 负屏幕原点，默认客户区，半偶舍入后 (-90,-70,2,4)，拒绝负值、零宽、越界、溢出输入和缩放塌缩 |
| RegionsTests 跟踪 | 9 | 两区稳定、独立变化与定期刷新，局部 (35,30,90,30) 到屏幕 (-765,60,90,30)，跳号、DPI、移动、乱序、失效、缺修订号、锚点置信度与越界 |
| SourceTests 适配 | 9 | 容量一只取 seq 2，保留入队 16 ms，假裁切参数 (30,40,100,60)。身份变化及丢窗锁定，最小化、隐藏、遮挡、未知暂停，恢复帧不能覆盖暂停，尺寸匹配不唯一或越界拒绝 |
| SourceTests 生命周期及隔离 | 6 | 等待和复制中取消、复制异常、复制时丢窗、空闲关闭、未消费关闭、同时在读和排队、迟到、重复释放。假句柄各释放一次。程序集引用断言排除日志适配工程和独立 System.IO 程序集，另静查 Vision 源无文件或日志入口。未做系统级文件访问跟踪 |

## 接入约定及差异

- 每个已确认窗口独立创建 LatestFrameSource，注入同一单调时钟。生产者持有订阅，按顺序 Publish 两次检查结果及独占句柄。WindowId 的 TitleRevision 由生产者在标题变化时更新，不传标题文本。只认扩展边界、外框、客户区中尺寸匹配的唯一矩形。序号从 1 开始，时间保留 TimeSpan 精度。单槽取最新，已在复制的帧遇失效通知会丢弃。连续失效合并为最近原因。
- 单消费者 await ReadAsync。无可用几何时返回 null，本地 LastFailure 给出原因，关闭也返回 null。几何可信但句柄返回空时 Frame.Valid 为 false，black 只表示模拟拒绝分支。两种情况均须暂停、清屏、Invalidate，禁止继续识别或自动切日志。lost 和 identity 要重新绑定新源。复制异常原样上抛，宿主须暂停，不应记录原文。调用方取消抛 OperationCanceledException，关闭取消在读并等待释放，句柄实现须响应取消。096 先使旧会话失效、停订阅、释放，失败保持暂停。
- SteamRegions 每会话单独使用。Track 接受领域帧或合成尺寸，区域修订号相同代表内容未变，缺项整帧拒绝。Pending 清旧值，Refresh 按布局顺序。重获后递增 steam-N。IRegionRecognizer 只预留签名，返回同帧同标定的领域 Observation，未知保留 null。不得把帧送入决策。没有引入日志读取、自动切源或推理路径。

## 实现缺口与未验项

1. 没有 Win32 枚举、选窗确认、真实 HWND 身份和标题复核、DPI 上下文、DWM 边界、Z 序遮挡检测。可见性和前后几何由调用方提供。没有 WGC 订阅、超时及设备丢失处理、原生资源关闭验证，未接入 OpenCvSharp。需先完成依赖兼容与许可评估。
2. 没有真实 IFrameHandle、表面映射、BGRA 到连续 BGR 的裁切复制、黑帧阈值检查或图像回放器。假句柄只记录矩形、返回空、等待或抛错，未分配像素，未验证有效像素分支。离线回放仅通过按序 Publish 元数据模拟。
3. 锚点和每区修订号均为合成输入。未实现角标查找、像素帧差、图像缓存、实际布局校准、手牌赤五、牌河副露、OCR、操作时钟、事件还原和同步。011–014 相关能力待后续授权与分卡，未提供可启用的 Steam ITableSource。
4. 未开窗、采集、运行图像或全局测试，未访问实机、真实日志、网络、账号、额度或推理，未发布。性能、跨屏缩放和准确率无结论。096 应保持真实视觉入口关闭，实测须另行放行。
