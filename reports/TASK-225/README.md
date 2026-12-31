# TASK-225 合成联调候选

dev/task-225，基线 f8c58f3d234d6dff9b689f89f4f309d747db0cfb。Windows x64、SDK 10.0.405、WPF net10.0-windows。无新增依赖。功能定向通过，视觉为候选。

## 227 装配入口

在 MahjongCodex.App.App 的 partial 文件中实现现有声明，以下是调用形状，RunBuiltInAsync 由 227 提供。

```csharp
static partial void ConfigureSynthetic(ref Func<CancellationToken, Task>? entry)
    => entry = RunBuiltInAsync;

// RunBuiltInAsync 在 Dispatcher 上构造独占服务、显式内置根和发现实例后调用
await ShowSyntheticAsync(builtInRoot, discovery, services, started, token);
```

- 仅精确 --synthetic-log 请求注册。无实现时 StartupRouter 返回 Unavailable，附加路径参数被拒绝。无参数沿用原 R2。UI 不接收任意目录，不从配置绑定来源。
- discovery 使用 219，可用同一实例的包装器关联合成标签和生成器。列表只显示脱敏 Label，不预选。开始消费一次选择，保留标签直到停读。SessionServices 时钟与计时器同源，Connect 只返回独占模拟传输。223 预热开启。
- started 为 Action<Guid,string,CancellationToken>，参数为候选 ID、east_only 或 hanchan、该代令牌。绑定后才调用，在此启动非阻塞合成追加，历史行不会触发建议。227 持有任务、观察异常、在取消时停止写入并等待释放，按 221 负责模拟进程的异步回收。禁止 async void 写入。停止、失焦、截断断开、关闭均取消，重选需重新列出。配置默认 config/synthetic.json，测试传独立 settingsRoot。
- 使用 V3.1 三页、独立非激活浮窗和 223 的 ISessionDisplay。主面板、浮窗按同一时钟检查原截止，旧代、撤销键和跨巡分歧不重放。Esc 隐藏，V 切布局，H 切显隐，沿用隐藏后不恢复已撤销旧建议的保护。仅窗口内响应，输入框与展开的选择框让行。

## 接口差异

- 223 没提供已核验实际动作、逐巡耗时和完整前缀。以 Tracker 的 match/hand/source-sequence 分组，只在内存保留最近 256 个已观察决策。巡次为本次观察的决策序号，未记录动作和未知耗时不补造。停止和换代清空，逐键撤销只清当前建议。需完整实际动作或耗时由子总控协调上游补证。
- Desktop/Preferences 在卡外，PreferencesView 写死演示文案且 CanApply 限 Demo。卡内用相同 PreferenceEditor、V31 样式与 DesktopSession 保存命令接合成显示偏好。只开放布局、不透明度和快捷键。配置架构要求来源与赛制，缺省存 AkagiLog 和 east_only，仅选择栏决定本次日志赛制。未伪造 DemoStatus，未修改演示配置。策略和预算由联调链路决定。

## 复验

```powershell
dotnet restore dotnet/tests/App.Tests/App.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
$env:TASK225_SCREEN='1'
dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task225
# 新 PowerShell 会话中不设置截图变量再跑同一命令
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原成功。首次编译尚无筛选匹配，模型测试 9 项通过，加入实窗后 10 项通过。扩充 V 测试后 150% 下 315 DIP 实际 315.333，严格相等曾失败，改为 ±0.5 DIP 容差，最终截图和普通两轮均 10/10，无跳过。VSTest 提示使用用户私有临时目录。覆盖撤销、分歧、立直、合法碰与过、他巡、截止不延长、复盘隔离、换代和拒绝未装配。WindowTests 用既有 match.repeated_east_only 的合成行、Transport 内存替身、手动单调时钟和系统轮询，验证 219→223→三页和独立浮窗，保存后返回主页，四代分别手动停止、截断、模拟 OnDeactivated、关窗，全部令牌取消。仅测试控件事件和 WPF 按键事件，未操作其他应用。断言模拟传输关闭、Application.Windows 为空、STA 线程退出，测试宿主正常结束，无另启常驻程序。

## 本地视觉证据

基准 3980c50 的 prototypes/desktop/index.html 与当前树一致，使用授权的 ../control/scratch/visual-v31/html-*-150.png。候选在 scratch/Task225/screens/，初版在 scratch/Task225/before/。由 dotnet/tests/App.Tests/bin/Release/net10.0-windows/MahjongCodex.App.Tests.dll 加载交付工程 DLL，调用 ShowSyntheticAsync，显示窗口后只渲染本进程对应 WPF 客户区，RenderTargetBitmap 使用实际 144 DPI。check-*.png 是人工并排浏览缩略图，尺寸记录按原图。无桌面截图。

| 原图后缀 -144.png | 实际像素 | 对照与复核 |
| --- | --- | --- |
| home、history、settings | 2160×1350 | 1440×900 DIP。顶部导航、金色首选、分离摸牌、双栏与风险层次保持。合成选择栏取代演示控制，正文下移。复盘显示本次观察和未记录项，设置只列有效显示选项。 |
| small、narrow | 1680×1140、1230×1275 | 1120×760、820×850 DIP。窄屏导航换行、双栏转单列，状态换行，下部需滚动。 |
| float、compact、other | 600×883、472×346、412×64 | 同巡分歧展开，V 收紧仍保留分歧，舍牌后仅状态。详细进张多于原型，浮窗更高。初版风险长文挤掉候选，改用 217 同款等级映射保留估计与依据，重拍确认候选和三家等级可读。启动后空白选择框已改为持续显示脱敏标签。 |
| ordinary、riichi、call | 472×247、600×457、600×246 | 单独注入合成展示夹具。普通紧凑、下家立直展开、碰与过保留赤五消耗。缺少风险显示未知，未收到建议显示等待。并非连续日志覆盖。 |

未验 125%、物理按键、跨应用真实焦点切换、穿透和最终包。227/228 在最终装配后按流程整体验收，含 20 场演示回归。此次未运行真实客户端、游戏、真实日志、推理、账号额度查询、外网、全局测试或发布。
