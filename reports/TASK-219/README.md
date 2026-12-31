# TASK-219 合成日志发现和会话绑定

Windows x64 10.0.26100，.NET SDK 10.0.405，基线 77cc656。C# App 与 WebStream 无新增依赖。所有输入由 Task219 在本树 scratch/Task219 随机子目录内创建并清理。只用合成 start_game、文件系统元数据和独占锁。

## 对照 102、112 与 218

- 每个 SyntheticDiscovery 实例首次成功扫描后固定一个显式本地绝对 logs 根。拒绝网络、设备、相对、上跳、短名、流名、敏感路径与重解析点。仅枚举直接会话目录，检查 inspector.jsonl，拒绝目录冒充文件和多硬链接。扫描只取元数据，使用零访问权限句柄，独占锁下仍能列候选。
- 按会话目录名序数排序，只显示序号和扫描字节数。与 102 不同，不提供本地原名和时间，遵循 218 的脱敏契约。无候选提示刷新，单个也须显式选择。根错误 pick_logs，根拒绝 check_read，失效 stale，无效代号 invalid_selection。Guid 只在当轮实例有效，选择有效编号即消费清单，失败后重扫。绑定与 TableSession 的代号由不同层管理。
- 逐级以不共享删除的目录句柄保护检查和打开过程。用卷号、文件索引、创建时间对照从盘根到文件的身份。连接及每轮复核验证只读打开。受保护 Tail 在构造、轮询、发布前每次重开都先验证实际句柄，再读取锚点或内容。轮换、失读或检测到截断时丢整批，返回一次 unreadable reset，关闭读取并废弃绑定，后续空轮询。旧字符串构造保留原轮换行为。

## 223 接线缺口

现有 OfflineHost.BindLogAsync(string, ...) 和 Flow(string, ...) 只接受路径，会丢失选择身份。请子总控协调 223 在其范围内为 Flow 增加接收 Tail 的重载，OfflineHost 增加对应入口并保留旧签名。218 接口无需修改。225 用 MahjongCodex.App.Runtime.Discovery.SyntheticDiscovery 获取清单和绑定。223 接管 ILogBinding 后在开流前执行以下两行。

~~~csharp
_ = await binding.VerifyPathAsync(lifetime);
var tail = SyntheticDiscovery.OpenTail(binding, lifetime);
~~~

将此单次创建的 tail 交 Flow 独占，构造失败时自行 DisposeAsync。不能把复核结果传给旧路径构造或输出到诊断。每轮串行 PollAsync 前调用 VerifyPathAsync，失效即撤销该代、清展示、释放 Flow 与绑定并等待重新选择。若复核后才断线，Tail 先发一次 reset，下一次复核会失败，可在轮询后立即复核以免等待下一轮。取消、停止和失败均释放，切换时创建新流并等待可信开局。绑定只接受本实现签发的对象。

## 限定复验

~~~powershell
dotnet restore dotnet/tests/App.Tests/App.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task219
python scripts/manage.py check
git diff --check
git diff --cached --check
~~~

本地锁定还原成功。首轮 14/15，完整路径排序与会话目录名排序不同，改按目录名比较并补三项回归。最终 18/18，0 跳过。VSTest 未设置 VSTEST_ARTIFACTS_DIRECTORY，使用默认临时目录。

| 预期 | 实测 |
| --- | --- |
| 不自动选择，不读候选内容，不泄漏目录名 | 独占锁下可发现、绑定拒绝，重名同大小可区分，旧轮、跨实例、伪造和复用均拒绝 |
| 越界和替换不可读 | 根与会话符号链接、文件符号链接及硬链接拒绝，祖先、根、会话换目录即使保留原文件仍失效，等内容替换拒绝 |
| 复核后不得误读 | 首次构造前替换抛 stale，轮询前轮换、换链、换目录、独占拒读、截断与改写再增长均只发一次重置，恢复原名不复活已失效绑定 |
| 正常和旧入口保持可用 | 历史与新增区分，空轮询保留连接，取消与释放生效，旧 Tail 轮换仍返回 replaced 和历史行 |

## 边界

依赖调用方明确授权合成根，无法从文件身份判定来源程序。沿用 084 长度和末尾锚点判定，同一文件原位改写且锚点不变可能无法识别。拒读采用共享冲突复现，未改 ACL 或验证根 ACL 拒绝，未做恶意并发换链压力测试。未运行全局或其他卡测试，未验证 223 集成、UI、真实日志、游戏、账号、额度、推理、worker 或外部服务。112 的程序、协议和权重非本卡范围。
