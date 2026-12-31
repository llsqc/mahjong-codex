# 第23批第二阶段 · Steam 独立验证中心

下文为本批启动指令，六卡已结束派单，不自动重启。[终验和限制](../reports/batch23b/README.md)。

授权至开发和离线验收。仅本地。禁止探测真实进程、枚举用户窗口、抓桌面、连接游戏、查询账号、读取私人数据、真实推理、网络、游戏输入、推送发布。唯一允许的实窗测试是本任务启动的自有合成测试窗，直接传明确 HWND。011–013 旧树保持冻结，仅可阅读源码。不得创建 CAPTURE_READY。实机须一级另收就绪确认。

## 组织

六个二级自主拆分第一轮各一张可验收卡，按 management/README.md 及 docs/15-integration.md 先提交委托再 assign、提交再 open、创建三级。仅一级绑定，各路线在本树 scratch/l3b.json 写 {"task":"TASK-xxx","session":"本次唯一代号"} 供总控绑定。不要复用旧 l3.json。按开发 SHA 审计复验 accept、合入本路线、复测 DONE。可见变更走 visual 独立审核。本轮均为单模块，交付包与跨模块复验由一级与 QA 在集成后执行。卡号按各路线 next。首波后停派。各树点加载 D:/MahjongCodex/scratch/activate.ps1，锁定离线 feed D:/MahjongCodex/scratch/feed，NuGetAudit=false。只做定向测试。外部依赖不新增，不改共享工程与契约。实测指标不作离线通过声明。

## 公共契约

见 dotnet/src/Domain/ValidationContracts.cs。以下类型为 public，使用无参构造（明确指定除外）。Bgr 为顶向下无填充三字节，坐标是客户区物理像素。Reading.Region 采用 docs/10-steam-calibration.md 的区域名。牌值 m1..m9、p1..p9、s1..s9、z1..z7，赤五 m0/p0/s0。中心、计分和操作仅允许固定枚举或短整数。置信度 0..1。Issues 为固定英文小写代码，禁止拼接外部内容。首轮实机前无标注数据，不伪造牌值。所有图像输出由一级从白名单结构重绘 PNG，禁止原图出识别器，无法确认牌桌不存画面。

- csharp 在 dotnet/src/Domain/ValidationNative/ 做 MahjongCodex.Domain.Validation.WindowFeed : IFeed，Windows PInvoke 获取指定 Steam 雀魂候选（只允许已核实进程名与标题，校验进程启动身份等），客户区、显示器、DPI，Grab 只指定窗口，禁截屏回退，最小化/遮挡/变化拒绝，异常可控。测试仅注入合成源或直接指向自己创建的合成窗口，禁止调用系统真实枚举。关注 Steam Unity 渲染兼容性，说明未测项。
- integration-game 在 dotnet/src/Vision/Validation/ 做 MahjongCodex.Vision.TableAnalyser : IAnalyser，黑边、有效区域、牌桌/结算检测、手牌及牌河、副露、宝牌、局况分区识别基线。尽可能实现真实通用像素检测、模板匹配和拒识，未校准返回未知；提供 public static Pixels Fixture(int step) 生成同链路合成牌桌，0 等待、1..59 对局含摸打变化、60 完赛。不得用 step 或隐藏标记旁路识别。写明实测依赖。
- features 在 dotnet/src/Replay/Validation/ 做 MahjongCodex.Replay.ValidationJournal(string root) : IJournal。每次新建独立会话，按序存储识别、事件、性能、脱敏关键帧和异常前后约2秒片段（有限缓冲），校验防路径穿越/链接，摘要报告、离线重读回放与状态跟踪恢复。Append 返回简短中文状态变化事件，安全图由一级生成，null 不存图。只接受安全结构，图片不转发原始源。提供 public static IEnumerable<Sample> Replay(string sessionDirectory)。
- desktop 在 dotnet/src/Desktop/Validation/ 做 MahjongCodex.Desktop.ValidationWindow(IControl control) : Window。独立可见中文验证中心，有连接和自动环境参数、多目标选择、状态/统计/延迟、区域可切换的安全 PNG 预览、事件异常查看、开始暂停恢复停止紧急停止、关闭释放、区分合成与授权。Changed 可从后台线程调用。以用户批准的上中下布局和现有桌面色彩为原型。交付独立测试宿主供 visual 审，委托 ui=true、reviews 包含 visual，向一级报告候选位置。
- visual 在 visual/ 或 tests/TASK-301/ 自主做验证中心视觉与 DPI 离线验证工具、布局检查和复验方案，另负责 desktop 独立审核。工具非生产 UI。仅本项目合成窗，不枚举其他窗口。桌面候选出来后按 SHA 复审。
- qa 在 qa/ 或 tests/TASK-701/ 做独立验收工具，输入一级合成会话目录（可引用 Domain 契约，识别文件 recognition.jsonl 为逐行 System.Text.Json Sample），验证安全脱敏、时间序号、关键帧/异常、性能统计和回放，先做合成正反例。与 features 核对落盘格式，后续总控发起候选复核。

一级负责新建独立进程、就绪门、统一采集循环、脱敏重绘、合成集成、验收和便携构建。离线程序默认只用 Fixture，禁止自动切换到真实窗口。旧版本不覆盖。
