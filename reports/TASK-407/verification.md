# TASK-407 练习桌独立检查点验证

## 调用与边界

在 Windows x64 本机可写根上为每个会话生成一个非空 Guid。使用 PracticeJournal.SaveCheckpoint(root, id, game) 增量保存。Checkpoints(root) 按 Guid 升序列出可读有效项，顺序不表示新旧。OpenCheckpoint(root, id) 返回指定 PracticeGame 或 null，不回退。仅在调用方确认正式保存成功或显式丢弃后 ClearCheckpoint(root, id)。缺失时清除可重复。调用方应串行化同会话的写入与清除。正式提交和清除不构成跨文件事务。

- 独立 practice-checkpoints-v1/{id:N}.mcp。文件由 MCP1、16 字节 Guid、槽号固定为零的 v1–3 正文与前述内容的 SHA-256 摘要组成。校验会话与内容，摘要用于损坏检测，不认证来源。v1 正文加摘要最多 1 MiB，v2–3 最多 2 MiB，另有 20 字节头。只持久化现有白名单数据，不保存原始事件、路径或身份。
- 开局无动作传 Plays=[]、Details=[]、Rounds 与 Hands 对齐、Operations=null，末局可为 unknown，EndScores 可空。正式 Save 仍拒绝零动作。无效输入拒绝，空 Guid 抛 InvalidDataException。文件系统错误透传。缺失、损坏或不可读单项不影响其他有效项，链接项不可替换或清除。
- 复用目录固定句柄和单链接检查。写入同目录独占临时文件并 Flush(true)，再一次无删除间隙的替换操作。替换前退出只可能遗留未发布的临时文件，枚举忽略。上级目录需有打开权限。

## 复测

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/local"
$env:DOTNET_CLI_HOME="$PWD/scratch/local"
New-Item -ItemType Directory -Force scratch | Out-Null
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/Replay.Tests --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false
dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~Practice
~~~

.NET 10 本地锁定还原通过。原有 19/19。首次新增测试中 Windows 锁定目标的替换失败为 UnauthorizedAccessException，原断言仅接受 IOException。调整测试允许两种文件系统失败，保留旧档和临时文件断言。最终 25 通过、0 失败、0 跳过。覆盖开局、正式隔离、会话分离、v1–3、无效写入、旧版保留、同目录替换、遗留临时文件、改名、截断、超长、重算摘要后的非法字段、重复清除、路径穿越、联接目录与硬链接。SDK 提示工具路径和工作负载，测试宿主使用默认临时目录，未更新依赖或全局配置。

只使用本树合成输入。未实际强杀进程、模拟物理掉电、恶意并发替换、文件符号链接或正式装配。独立跨进程复验由 features 负责。未接触真实数据、账号、网络或推理。
