# TASK-084 网页文件与同步 · REVIEW

dev/task-084，cs-stream 起点 677a114。Windows，.NET SDK 10.0.405，net10.0，System.Text.Json，xUnit 2.9.3，Test SDK 17.14.1。沿用 081 Domain 端口与 082 Parity，080 合成基线 a505fbfccfe48917462103a1d20c98828f910412。旧 src/web/tail、guard 与 073、076 测试仅作只读参考。

## 复验

工作树根目录开始。唯一包源为子总控只读缓存，临时日志和本地包都在本树 scratch。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/WebStream.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/WebStream.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原 4 个工程成功。Release 24/24，失败 0，跳过 0。初次硬链接测试使用了不存在的 File.CreateHardLink，改为 Windows CreateHardLinkW 后编译通过。仅 VSTest 提示临时产物目录回退。未改工程或锁文件。

| 验证 | 实际结果 |
|---|---|
| GuardTests 9 项，参考 076 | Fixtures.Load 校验清单，guard.expired、gap、history_duplicate、rotation_replay 共 4 例 19 行。按 ManualClock 推进，逐行比较 op、allow、reason，差异 0。另测同流失同步、迟到旧代、缺 reset、顺序变化、先到响应、异常局界、时钟回退、4999/5000 ms、十万条容量不淘汰 |
| TailTests 15 项，参考 073 | 合成临时文件逐字节 UTF-8、CRLF、初始跨界半行、忽略无关种类、64 KiB 超长仅一次重置、1001 行连续。等前缀替换、缩短、截断重长、独占锁失读与恢复、取消前置、重复关闭、路径和硬链接拒绝符合预期 |
| 清洗和恢复 | 非法编码、重复键、坏 JSON、数值溢出、非法牌码等返回短码。起手与摸牌仅本人可见，非本人及冲突响应丢弃，移除身份、meta 和路径。11 种公开事件按字段比对。损坏后旧座位作废，重建前禁止放行，重放不再放行 |
| 两端口串联 | 复用 guard.expired 的 4 条 data 写入临时 JSONL，清洗后逐项精确相等，送 Guard 后结果与原期望相等。此例不重复计入基线数 |

## 组装与边界

MahjongCodex.WebStream.Tail(string path) 实现 IWebTail，Guard() 实现 ISyncGuard。单消费者串行调用，构造时固定历史末尾，传入同一起点的单调 TimeSpan。实际为同步文件读取，按块检查取消，调用方宜放在后台。中途取消丢弃本批，下次重置并按历史重建。失读持续时只发一次 reset。下游异常调用 Desync 保留游标、时钟和去重摘要，只有全新流或关闭才 Reset。Allow 只表示可继续检查，合法动作、唯一匹配和最终截止仍由下游负责。

- 限 Windows 本地普通 logs/会话/inspector.jsonl。逐级拒绝重解析点，句柄核对卷号、文件编号与链接数，读后重新打开核验。沿用旧末尾最多 4096 字节摘要。原地改写若长度未减且校验区完全相同可能漏检。目录检查和打开不原子，单批内存随完整行数增长。
- C# 时间和行元数据受端口类型约束。JSON 按 System.Text.Json 默认深度 64，reaction_ms 用 decimal，极端深度或高精度小数与 Python 可能有差异。映射网络盘也拒绝。基线无未解释差异。
- 未注入读后瞬间换目录、父目录重解析点或读取中取消的竞态。未运行 Python 旧测试、其他卡测试或全局测试。仅合成数据，无捕获、worker 或推理调用，未接触实机、真实日志、网络、账号、额度及发布。未验证真实格式、端到端展示或性能。
