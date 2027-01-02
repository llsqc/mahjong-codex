# TASK-417 第35批 逐巡复盘标题尾部短语换行

状态 DONE
优先级 P0
模块 ui
依赖 TASK-416
工作树 feat-417

## 归属与委托

features，遵循 docs/review-title-scope.md 和 management/orders/TASK-417.json。visual、qa 用指定交付包独立复核。

## 实现与验收

- 沿用 C# / .NET 10 WPF。只修正逐巡复盘标题末尾“不同”孤行，保持原文、字号、统计口径、原有功能及其他数值单位换行。末段如“2次与参考不同”按完整短语自然换行，宽度足够时不额外断行，不硬编码数字或宽度。
- 补正式控件坐标断言，检查 1120×760 客户区及同尺寸外窗、580/760/1440、多位数和足够宽时同排。175% 原窗和 125% 离屏，保留合成对照、定向截图位置和命令。窗口分段使用 Local\MahjongCodex.CheckJoint.WindowFocus。
- 仅合成离线、项目测试窗口和定向截图。禁实发、真实日志、对局、游戏、额度、全屏截图、联网、全测、全局修改、清理、推送发布。六冻结不变。只在本卡树提交并交接，止于 REVIEW。

## 进度

依赖已验收，按第35批授权登记。

本树 scratch/base 保留改前，scratch/art 为候选，scratch/sdk、tmp、packages、local.config 隔离工具配置，scratch/joint-* 保留合成验证与定向图。

生产 1c81309，探针 884d911。离线 Release 与 --layout 通过，四档及1120外窗对应内容区、两档 DPI 和两组计数共20组坐标见 reports/TASK-417/README.md，交接 progress/handoffs/TASK-417.md。待指定同包复核。

第35批功能线正式验收完成。开发 e15bd2d15e48b17c6cf09d4a36677cf941e29a26，features、visual、qa 同包 PASS。accept 通过，合并后三项定向复测全部通过，20组标题坐标均同行，证据见本卡交接和同 SHA 审核报告。
