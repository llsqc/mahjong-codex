# 第 23 批第八阶段 · 图形化练习

已停派。见[验收结果](../reports/batch23i/README.md)。以下为开发约定。

用户已授权第八阶段开发和离线验收。只启用 desktop（二级自主拆一张 UI 卡，派一名三级，scratch/l3i.json 写 {"TASK-502":"唯一代号"} 供一级绑定）、visual（只做仓库要求的独立界面复核，不启动 Steam 视觉，不开发新卡）。沿用 batch23b 的 UI 验收及管理流程，先同步派单再创建开发树，visual 只对开发 SHA 复核，二级自行组织验收合并。仅合成数据、自有 WPF 窗口或离屏渲染，禁止读实机数据、外部窗口、游戏、Akagi、Steam、推理、网络、发布。用 ../../scratch/activate.ps1 和本机 scratch/feed。

## desktop 共享图形牌面

在 dotnet/src/Desktop/Practice/ 内实现可复用 public sealed class PracticeBoard : System.Windows.Controls.UserControl，命名空间 MahjongCodex.Desktop.Practice，无参构造，public void Present(BoardFrame frame)。同命名空间定义 public sealed record BoardFrame(bool Review, string Status, string Round, string Score, string[] Tiles, int DrawIndex, int PlayedIndex, int SuggestedIndex, string Action, string Detail, string[] Dora)。索引均从 0 开始，-1 表示无。传入已排序 0..14 张 Tile.Code 的手牌含摸牌，摸入放最后，宝牌指示 0..5。Action 是大字推荐动作如“手切 3万”、“碰”、“等待匹配”，Detail 如“实际 摸切 6索    ·    建议不同”。Status 约 8 字，Round 如“东 2 局 · 1 本场”，Score 如“25,000 点”。空牌及无匹配、历史恢复、过期状态不得残留高亮。复盘即使无参考也标实际牌。仅此组件与合成测试，一级实现顶层窗口、导航按钮、计时、选局和装配。

要有精致真实的日麻牌面，原创 WPF 矢量绘制万筒索字牌、赤五，推荐牌醒目高亮、实际牌对照、摸入分隔，同张兼有标记不冲突；中文清晰，明暗层次好，深蓝绿底 #102D30、象牙白牌、金色推荐、珊瑚色实际，尺寸自适应。可用 Viewbox。整体组件目标 840×360 DIP，适配 620×266 到 1100×472。不要弹窗、依赖外部字体资源、文件或网络。提供合成预览方法供 visual 独立核验。

## 一级

沿用第七阶段的只读会话和复盘存档，提供可选置顶的独立窗口、停止、过期撤销、图形化逐局逐巡和分歧导航、计时诊断、合成包验收。只在用户确认后另行实机。
