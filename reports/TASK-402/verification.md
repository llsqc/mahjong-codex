# TASK-402 定向验证

Windows x64，.NET 10。仅本机离线 feed 和 demo-01、demo-20 的合成短序列夹具，验证库层协议。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/local"
$env:DOTNET_CLI_HOME="$PWD/scratch/local"
New-Item -ItemType Directory -Force scratch | Out-Null
'<configuration><packageSources><clear /></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/Replay.Tests --configfile scratch/offline.config --source D:/MahjongCodex/scratch/feed --locked-mode -p:NuGetAudit=false
dotnet test dotnet/tests/Replay.Tests --no-restore --filter "FullyQualifiedName~JournalHistoryTests|FullyQualifiedName~MatchJournalTests"
~~~

锁定还原成功。最终复跑 15 通过、0 失败、0 跳过，含既有 10 项和新增 5 项。覆盖旧版 JSON、槽号间隙与重复对局、筛选、缺档、坏档、回调拒绝和异常、跨根往返、只读快照、输入被改写、未知版本、损坏或超长包、重复字段、重算摘要后伪造内容、失败不追加、越界路径及 Windows 硬链接。测试宿主提示 VSTEST_ARTIFACTS_DIRECTORY 未设置，使用默认临时目录。

## 调用约定

- History 仅列有效原槽，降序。格式 null、east_only 或 hanchan，未知格式抛 InvalidDataException。忽略非正式文件和不可读、校验不通过的单槽。Open 对越界、缺失、不可读或拒绝的指定槽返回 null。Export 遇到这些情况抛 InvalidDataException。根路径错误与回调异常透传。Load 保持只看最新正式槽，回调拒绝返回 null，坏档报错，不自动回退。
- 单条包最多 65536 字节。依次为 ASCII MCJ/1 加 LF、UTF-8 v1 单条 JSON、前两段的 SHA-256 原始 32 字节。无路径、槽号、原始牌谱或建议。摘要检测损坏，来源可信性依赖装配方使用已验 SHA 的冻结库严格核对 ID、赛制、事件数、完整序号与积分。回调收到只读副本。
- Import 对包快照检查长度、头、摘要、严格 JSON、结构与回调，不通过抛 InvalidDataException。仅通过后走原 Save 原子追加并返回 matchId，不覆盖已有记录。重复导入产生独立槽。空引用按参数异常处理，文件系统异常透传。
- 未测跨线装配、全量冻结库、跨进程与最终包、非 Windows、物理掉电和恶意并发替换。未使用实机、真实日志、推理、账号、070 账本或网络。
