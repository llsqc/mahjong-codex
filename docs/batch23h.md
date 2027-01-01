# 第 23 批第七阶段 · Akagi 快速提示与复盘

本阶段已停派。见[离线验收](../reports/batch23h/README.md)。以下为开发约定。

用户仅授权 integration-game、features。各二级自主拆一张卡，派一个三级，沿用第六阶段流程，scratch/l3.json 更新本次唯一代号供一级绑定，复验本线合入。只用合成数据，不读真实日志或存档，不启动 Akagi、游戏、Steam、网络或推理，不动冻结卡，不发布。一级负责装配、提示刷新、牌图、集成测试、便携包和停派。

## 共用接口

保留旧构造和行为。WebFlow 的 PracticeEvidence、Replay 的 PracticeDetail 均新增 public string? MissReason { get; init; }。只允许 null 或 repeated_early（重复触发遇到早于事件时间戳的响应，存在错配风险）、no_window（没有合法决策窗口）、no_match（其余没有可信匹配）。已匹配只能为 null。旧档没有该字段时保持 null。过期与未输出继续由原字段表达。

## 网页接入

在 WebMatch/WebFlow 跟踪同巡未匹配原因，合成复现同局再次摸南时响应提前 2ms、首次提前、过期、清理与合法重复等。时间戳可能串巡时保守拒绝，绝不绕过合法性或时效，不追认为实时匹配。无需改界面或存档。

## 复盘存档

在 Replay 中持久化并校验 MissReason，兼容旧档。提供纯文本牌图组件 public static class PracticeTiles（MahjongCodex.Replay 命名空间），public static string Render(string[] tiles, string? played, string? suggested)，用等宽多行字符牌面清楚区分万筒索字牌红五、实际和建议，同牌只标一次，普通 Windows 控制台不依赖特殊麻将字体。另提供同参数 RenderChinese 用于默认中文等宽输出。三级自行设计并覆盖合成测试，一级负责在复盘接入。

