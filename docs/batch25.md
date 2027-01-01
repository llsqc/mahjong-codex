# 第25批 · 四人练习长局稳定与复盘恢复

离线验收已完成，已停派。见[验收结果](../reports/batch25/README.md)。以下为开发约定。

仅 integration-game、features（仅复盘存档）、qa 三路线。沿用第24批各二级自主拆一张非 UI 卡并创建一名三级、独立复验、合入路线，派单后在本路线 scratch/l325.json 写 {"TASK-编号":"本次唯一代号"} 供一级绑定。仅用合成数据，不读真实日志或用户存档，不运行界面、实机、游戏、网络、Steam、真实推理，不动冻结卡，不推送发布。使用 ../../scratch/activate.ps1 和 ../../scratch/feed。保留旧测试，不更改其他路线。一级独立装配。

## 网页接入 integration-game

在 dotnet/src/WebFlow 新增 MahjongCodex.WebFlow.PracticeBoundary 公共类，接口同 tools/Practice/ReplayBoundary.cs（Forward、Remember、Muted、Recoveries），一级负责切换调用。保留原全场严格校验、历史隔离和失同步拒绝。支持局内 start_game 后仅重发当前局从 start_kyoku 至现有末尾的完整相同前缀，允许同局多次，校验本人、局首和每个事件，混入历史响应不泄漏、不重复。全局和本局都可能时保守，不能凭相同分数猜测。新鲜触发后再开建议。独立合成测试。兼顾 WebMatch 重复对手舍牌和紧邻早到响应，只在能唯一验证时恢复，禁止放宽来源、时限和防串巡。优先完成重连。不得更改 tools。

## 复盘存档 features

只在 Replay 及对应测试开发。为未完成记录提供独立安全检查点存储。public static partial class PracticeJournal 新增 public static void SaveCheckpoint(string root, Guid id, PracticeGame game)、public static PracticeGame? OpenCheckpoint(string root, Guid id)、public static void ClearCheckpoint(string root, Guid id)、public static IReadOnlyList<Guid> Checkpoints(string root)。无正式历史污染，按会话隔离，异常退出旧或新完整、原子替换、校验、路径保护，坏档隔离，兼容正式 v1–3。允许最后一局仍 unknown，允许刚开局零动作 Details/Plays 为空 Operations=null。不可保存原始事件、路径和身份。一级负责调用和恢复。不要修改规则。

## QA 自动化 qa

qa/ 下开发独立双赛制长局重连合成样本生成器及负例自检。基于已有合成 demo-v1，覆盖至少一整场半庄和一场东风，跨局四次仅重放当前局（末局两次），补发历史建议，完整终局、局中截断、前缀分歧、换座等。输出可直接追加到空 inspector.jsonl 的合成行、清单及预期，说明复验命令，一级负责送入正式 Session。不要读用户数据。

## 一级整合

增量和逐局检查点，独立未完成记录，正式终局单次保存，显式指定场次离线导入和重建、失同步保留诊断，规则与提示安全边界，跨线长局及负例、兼容回归、便携包。暂不进行第五轮实机。
