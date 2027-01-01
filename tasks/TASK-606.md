# TASK-606 练习桌完整前缀恢复与响应隔离

状态 DONE
优先级 P0
模块 state
依赖 TASK-605
工作树 reconnect606

## 归属与委托

第25批 integration-game 在 integration/integration-game 独立验收，按 management/orders/TASK-606.json 与 docs/batch25.md 执行，无 UI 或跨线前置。

## 技术选型

C# / net10.0，复用 WebFlow 与 WebMatch，参考 tools/Practice/ReplayBoundary.cs 和 Session.cs，旧入口、共享工程及依赖不改。

## 目标

新增 public MahjongCodex.WebFlow.PracticeBoundary，Forward、Remember、Muted、Recoveries 与旧接口一致。严格校验整场和当前局多次重发，核对本人、局首和全部事件，拒绝歧义、分歧、跳号与历史泄漏，新鲜触发后才可再提示。兼顾 WebMatch 重复对手舍牌及紧邻早到响应，仅在可唯一验证时恢复，保留来源、时限及防串巡。一级负责切换入口。

## 写入范围

仅 dotnet/src/WebFlow/PracticeBoundary.cs、dotnet/src/WebMatch/Matcher.cs、dotnet/tests/WebMatch.Tests/Task606/、dotnet/tests/WebFlow.Tests/Task606/、本卡、progress/handoffs/TASK-606.md、tests/TASK-606/、reports/TASK-606/。临时文件本树 scratch。仅离线合成，禁止接触真实日志或存档、游戏、Akagi、界面、Steam、推理、网络、账户额度、070、跨树修改和发布。不改 tools。

## 验收

本机锁定离线还原，dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter FullyQualifiedName~Task606 及 WebMatch.Tests 定向回归。覆盖双赛制、同局多次及全场重发、历史响应、同分异局、换座、分歧、截断、早到、重复与失同步。交接记录命令、结果、未验项，管理检查及 git diff --check。

## 进度

合成重连与响应隔离实现完成。WebFlow 70 项、WebMatch 69 项通过，详见 reports/TASK-606/README.md。已通过 audit、[路线独立复验](../management/reviews/integration-game/TASK-606/db7031496720b0d38c341ba63fbfe4de8fdb5d9f.md)及 accept。合并候选 WebMatch 69 项、WebFlow 70 项通过，零失败零跳过。正式入口切换与跨线装配待一级。
