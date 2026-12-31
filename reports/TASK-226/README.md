# TASK-226 复杂合成日志回放

Windows x64，.NET SDK 10.0.405，基线 ae6e91c。仅使用本树 scratch/logs 下随机子目录，先建空 inspector.jsonl，再打开 Flow 并追加。生产 Tail、Guard、Tracker、Matcher、Scheduler 经 Flow.PollAsync 串联。ICodexClient 在内存中返回同键、同参考动作和 ukeire 事实，Cloud 仅为模拟结果走过验证分支的标记。未启动子进程。

```powershell
dotnet restore dotnet/tests/WebFlow.Tests/WebFlow.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/WebFlow.Tests -c Release --no-restore --filter FullyQualifiedName~Task226
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原成功。定向测试 27 通过，零失败、零跳过，最后一次测试阶段 8 秒。VSTest 提示未设 VSTEST_ARTIFACTS_DIRECTORY，使用用户临时目录。无工程或依赖修改。

## 连续比赛与 227 使用方法

读取 tests/TASK-226/matches.json，按 format 过滤并保持数组顺序，每赛制独立一个 Flow，连续八场。file 相对 tests，仅读取原文件的 format 和 events，events 数量按清单核验。每行紧凑 JSON 加 LF。ts_ms 从 1 开始逐行递增，跨场不断。MJAI 行只带 kind=mjai_event、ts_ms、event。按 Replay.cs 的 Continuous 在每局首摸、end_kyoku、约 16 Ki 字符及场尾分批轮询。

firstDraw 是每局本人第一次摸牌在本场 events 中的零基下标 i。读到该行先轮询，再推进虚拟时钟 25 ms，追加一条 kind=bot_reaction、actor_id=0、trigger 为本次摸牌、action 为本人同牌摸切的响应，带新 ts_ms。只依赖当前可见牌，原始后续事件不变。先等本次轮询完成再送下一批。预期键 web-M/H/i，M 与 H 分别是赛制内场次和场内局次，均从 1 起。silent 列出的 i 无活动键、请求和建议。

|赛制|场|局|原事件|插入响应|模拟请求|新建议|旧建议|
|---|---:|---:|---:|---:|---:|---:|---:|
|东风|8|40|3725|40|38|38|0|
|半庄|8|73|7060|73|72|72|0|

首轮探测若假设每局首摸都可决策，两组断言均失败。122-01 第 270、123-03 第 409、125-01 第 362 个零基事件缺立直按钮证据。独立调用 Rules.Inspect，空按钮得到 buttons，加入 riichi 后动作集完整。正式回归将三处固定为负例，不向日志补按钮。其余 110 次均核对活动键、参考键、动作、来源、请求顺序、单次展示和 25 ms 虚拟耗时。该耗时是注入间隔，不能代表服务性能。原 122–125 涵盖荣和放铳、三类杠与补摸、荒牌连庄和延长，结算对照沿用 222，未重算支付。

## 故障与边界

- 227 可直接读取 tests/TASK-226/steps.json，配合 tests/TASK-222/streams.json 同赛制 repeat。每步按 rows 零基下标顺序取行，一次追加并轮询，stampOffset 只加到该步的 ts_ms。delay 所在步写入前推进 499 ms 取 inside 或 500 ms 取 limit。对应字段缺省时应静默，active 若存在则核对活动键。两种路径各只展示 /1/2 和 /1/10 两次。覆盖 106 的提前界限、同牌旧戳、重复和消耗后重送。另测 3500 ms 参考截止及 5000 ms 失效，含未答重复摸牌，零请求。
- 两赛制各六次挂起请求后注入缺文件、替换、时钟回退、漏摸、错序或坏行。断开后撤销、清空、拒绝残行与历史重放，再用 222 的 pon_after_reach 加 1000 ms 恢复。新窗口内完成旧请求，只允许新键显示。12 次取消均观察到令牌撤销，每例两次调用一次展示。另测同字节文件替换，旧半行续写只作历史。Tail 自编连续序号，文件无法直接指定缺号，另用生产 Guard 验跳号、回填、缺 reset 与旧代。
- 沿用 103 的分批积压检查。每赛制 32 批各 512 条重复反应，每批超过 64 KiB，首批尾随舍牌。首批有效反应也应在派发前失效。两组均零误请求，后续事件序号均为 16394，恢复后各一次新建议。连续场各批比对已写序号，局末核对结束事件，场尾回到 Waiting。常规轮询收敛后检查无在途任务、独占打开日志，释放后删除临时文件及独立目录。仅证明所测文件无冲突句柄和批尾无可见积压，未测全进程句柄趋势或长时资源上限。

全部用例合计 146 次模拟调用，12 次受控取消，134 次新建议，旧建议零次。展示统计以 Flow 返回为准。未验证 UI、实机、真实日志、真实服务、额度或推理，未改 117，未运行全局测试。无新增公共接口请求。
