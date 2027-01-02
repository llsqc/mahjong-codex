# 第31批 · 文案与麻将知识库本地交付

## 使用与回退

主仓 scratch 下的 Batch31-Readability-2 是独立便携目录。保留整个目录，运行 MahjongCodex.exe。也可将同名 ZIP 解压到新的可写目录，先核对同名 .zip.sha256 和包内 SHA256SUMS.txt。没有迁移历史记录或配置。

- 在尚未连接的「对局助手」或「逐巡复盘」打开「麻将知识库」。七类共 49 项，支持中文、日文、别名和罗马字检索。选择相关词后可逐级返回。宽窗口并排显示目录与词条，窄窗口分开显示。Enter 打开，Esc 逐级返回。
- 收藏保存在本地 mahjong-favorites-v1.txt。文件损坏或不能写入时仍可阅读，本次修改仅在当前窗口保留。
- 练习中点正文带下划线的词可就地查看简释。逐巡复盘还可查看完整词条并返回原处。查词不会重新请求建议。
- 当前建议和上一巡回看分开说明。分歧按已有证据解释，向听数不同时不以进张张数直接判优。通过试打查看其他合法选择，再返回首选。进张上限包含未明的对手手牌，并非牌山剩余数量。
- 回退时关闭新版，直接运行主仓 scratch/Batch30-Action-1/MahjongCodex.exe。不要混用两版文件或用指向早期版本的 Rollback.ps1。新版收藏不会自动同步到旧版。

## 构建与总控复验

TASK-413 开发提交 13ce902cf448e5c98326aae04c77eb40110ace59，TASK-503 开发提交 595f16c94c3e838c6e81ffe3b17263dabb398ba1。联合树 ebf9e59498d618147e97873950e5b4c77dcfe026。在隔离导出目录核对 20 份演示数据后，使用本地 .NET 10.0.405 和离线源运行 migration/package/Build.ps1 -Task228 -Unified -Name Batch31-Readability-2。编译零警告、零错误。

ZIP SHA256 为 `F1146616E10F444F5A16D666503F05A399A40E16F3F229CDEE98A3040E2F8CA0`。清单不包含清单自身。新包、Action-1 和 TwoTurns-1 各 523 项校验通过。未覆盖原目录。

- CheckJoint 引用 CandidateDir 的 15 个项目 DLL，逐一比对哈希。无参数合成回归包括迟返、乱序、失效、取消、鸣牌、脱敏和模拟额度边界。--midpoint 记录首个场景 190 ms 显示 Akagi，427 ms 显示两个结果。其间试打二万和五万，返回首选，模拟调用共一次。两巡重叠时两次模拟。时间含测试等待，不代表实机性能。
- --library 校验 49 条内容结构、别名、关联、输入法合成事件、空结果重进、收藏读写与故障。复盘第 2/2 条分歧、本局第 3 次舍牌，查词往返滚动位置 45 → 45。
- --window 在 168 DPI 下检查 1440×900、1120×760 及 580×740 词库往返，覆盖跨巡更新、迟返、同批响应与舍牌。总控截图在本树 scratch/full-ebf9e59498/scratch/joint-b236022e4eae40f691ab9759ed325d03/。已人工查看宽屏现物牌例和紧凑双巡界面。紧凑窗口需要纵向滚动。
- 源码构建 Compare.dll，离屏 22 + 15 项通过，--window 另含 21 项窗口交付检查。独立视觉与质量记录以交付包为准。

全程仅用合成数据和模拟服务。未启动游戏、读取真实日志、实发推理或验证真实对局，不以模拟事件代替真实输入法及实机时延验收。未全测、未清理、未推送或发布。

## 便携启动与独立审核

ZIP 内含版本目录。前一候选首次在上层查找 exe 未启动，进入版本目录后成功。最终包在子进程清空 DOTNET_ROOT 与 DOTNET_ROOT_X64 后启动空白副本，确认 coreclr.dll 位于包内 runtime/shared/Microsoft.NETCore.App/10.0.16，主窗 Mahjong Codex 响应并正常退出，退出码 0。没有选择会话。

第一版 2b3680a 在六组条件下有四组自动滚动，挡住标题与返回按钮，见[退回记录](../management/reviews/visual/TASK-413/2b3680a64384477c2fb2364de660efe21c9fcca1.md)。结果列表的自动选中现在只在列表内滚动。第二版总控另跑 --library-window，1120×760 与 760×720 在 168 DPI 初开、检索、清除和再次进入的外层偏移都是 0，返回按钮距顶部 22.86 DIP。主动滚动到 95 DIP 后，关联词和复盘返回均保留 95 DIP。

- TASK-413 [features 复核](../management/reviews/features/TASK-413/13ce902cf448e5c98326aae04c77eb40110ace59.md)、[qa 复核](../management/reviews/qa/TASK-413/13ce902cf448e5c98326aae04c77eb40110ace59.md)、[visual 复核](../management/reviews/visual/TASK-413/13ce902cf448e5c98326aae04c77eb40110ace59.md)
- TASK-503 [desktop 复核](../management/reviews/desktop/TASK-503/595f16c94c3e838c6e81ffe3b17263dabb398ba1.md)、[qa 复核](../management/reviews/qa/TASK-503/595f16c94c3e838c6e81ffe3b17263dabb398ba1.md)、[visual 复核](../management/reviews/visual/TASK-503/595f16c94c3e838c6e81ffe3b17263dabb398ba1.md)

六份决定均通过。visual 按 V3.1 3980c50、1440×900、1120×760、760×720 和 120、168 DPI 复验。第二版从助手及复盘进入时六组均显示完整返回按钮。125% 为 WPF 布局复测，未修改系统缩放，未验证该比例的系统原生边框及跨屏切换。1120 宽时“多10张”的单位可能另起一行，页首与推荐卡均有“本巡建议”，内容可见。QA 的双家立直合成样本中 12 处正文链接开合共 24 项通过。旧包仅校验文件，没有启动旧版或迁移数据。
