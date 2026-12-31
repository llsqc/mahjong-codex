# TASK-600 冻结合成对局事件源

状态 DONE
优先级 P0
模块 replay
依赖 -
工作树 frozen600

## 归属与委托

第23批 integration-game 子总控在 integration/integration-game 独立复验，按 management/orders/TASK-600.json 执行，无跨线前置或 UI 改动。跨线装配由一级负责。

## 技术选型

生产和测试使用 C# / net10.0，dotnet/src/WebStream 与 dotnet/tests/WebStream.Tests。复用 Domain 和 228 的 demo-v1，参照 App/UI/ReplayIndex.cs，不新增依赖，不改旧入口。

## 目标

按 docs/batch23.md 实现 MahjongCodex.WebStream.FrozenRows.Read(string directory, string matchId, IClock clock, CancellationToken token)，返回 IEnumerable<WebRow>。只接收冻结清单 demo-01 至 demo-20，核验可信 SHA，拒绝链接和越界，单文件校验后按需输出 events，Seq 从 1，Seen 取当前时钟，隔离 annotations。

## 写入范围

仅 dotnet/src/WebStream/FrozenRows.cs、dotnet/tests/WebStream.Tests/FrozenRowsTests.cs、本卡、progress/handoffs/TASK-600.md、reports/TASK-600/、tests/TASK-600/。临时文件仅本树 scratch。仅用获准合成数据及离线 feed。禁止实机、真实日志、推理、账户额度、070 账本、联网、推送发布。公共接口冲突停报。

## 验收

锁定离线还原后 dotnet test dotnet/tests/WebStream.Tests --no-restore --filter FullyQualifiedName~FrozenRowsTests，逐场核对全部事件、序列与时钟，覆盖取消、篡改、非法 ID、链接、单文件及旁注隔离。记录命令、结果与未测项，运行管理检查及 git diff --check。

## 进度

已完成合成事件源与 13 项定向测试，20 场共 13,826 条事件，完整夹具零失败零跳过。详见 reports/TASK-600/README.md。integration-game 已通过 audit、独立复验与 accept。合并候选 dotnet test dotnet/tests/WebStream.Tests --no-restore 37 项通过，零失败零跳过。[复验记录](../management/reviews/integration-game/TASK-600/3f06a4a9dc5b7ccaf05c7d3fa641514c4574ecbc.md)。跨线装配待一级。
