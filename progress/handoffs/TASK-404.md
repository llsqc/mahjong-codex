# TASK-404 交接

- REVIEW，dev/task-404，feat-evidence，基线 24c1feb90ba5af570004bde8e7e525f6f873daa7。
- 保留 v1 构造及格式，v2 同目录追加逐巡证据、局况、座次与恢复计数。详细约定见 reports/TASK-404/verification.md。
- 仅修改 PracticeJournal.cs，新增 PracticeJournalV2.cs、PracticeJournalV2Tests.cs、本报告、卡片及交接。无共享接口请求。
- Windows x64 SDK 10.0.405，本地 feed 锁定还原成功，dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~PracticeJournal 合成定向 11/11 通过。
- 未验跨线、整包、掉电与恶意并发替换。保持真实日志、真实存档、实机、推理、联网、账号及 070 等冻结。
- 上级 features，委托 management/orders/TASK-404.json。开发提交后停工。下一步在 features 树先 git status -sb，核对开发 SHA、交接与独立复验，一级另验装配。
- 组装方应保证两数组齐备，匹配及首显时序符合 5 秒有效期。缺失手牌用空数组。v2 单槽上限 2 MiB，v1 保持 1 MiB。
