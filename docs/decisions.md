# 关键决策及适用范围

记录仍影响当前选择的结论。修改时补充依据、替代关系及适用版本。历史测试许可不随决策延续。

| 时点 | 选择与理由 | 依据 |
|---|---|---|
| 首版至网页路线 | 四人日麻，东风与半庄。优先本人授权的网页 AI 练习桌，玩家自行操作。Steam 视觉独立暂停，不作为网页接入前置条件。 | [原计划](../开发计划书.md)、[网页契约](12-web-contract.md) |
| 第17批起 | 生产默认 C#，已有 Rust worker 按需复用，保留 Python 对照，避免双套生产实现。 | [迁移方案](migration/README.md) |
| 217、228 | 保留 20 场演示与独立悬浮窗。228 双模式作为离线回归参照，避免把旧包当成当前入口。 | [228 记录](../reports/TASK-228/README.md) |
| 第28–30批 | 从独立引擎探索到 Practice、History 归入正式 App。用户只打开 MahjongCodex.exe，实时提示优先，复盘与设置从简。 | [第28批](../reports/batch28/README.md)、[第29批](../reports/batch29/README.md) |
| PR #5 → 961a87a | 原版 Akagi 已提供追加日志和参考，正式入口切回读取该会话。此前 ChromeReader 和独立引擎的依赖与验证只适用旧版。 | [旧接入说明](../reports/batch30/reader.md)、[现行说明](../migration/package/Unified.txt) |
| 865d007 | 为尽早提供参考，先显示 Akagi，联合模式再由 Codex 判断。保留上一巡文字，不能当作本巡有效操作。 | [当前架构](architecture.md) |
| 6e12cd2 | 按本人下一次实际舍牌淘汰上一巡。Codex 回看可以晚于操作时限，过期结果不能恢复操作高亮。 | [两巡机制](architecture.md#推理与回看) |
| TASK-411、412 | 日志练习以实际操作为准。预热明确等待两条通道的内层异步任务，防止初始化未完却显示就绪。旧包曾在发送前失败，不能据此断定整场都因同一原因失败。 | [推理复验](../reports/TASK-411/verification.md)、[展示复验](../reports/TASK-412/check.md) |
| 方案 A | 一级默认只分析规划和授权内审查。分发与亲改分别授权，避免自动扩项。每次交接刷新快照。 | [治理](14-governance.md)、[接任](../CONTROL.md) |

界面延续 [V3.1 原型](../prototypes/desktop/index.html)，基准提交为 3980c50b37aab23753a620f7fcb9529603041725。保留对局助手、逐巡复盘、偏好设置三页及墨绿牌桌、白色卡片、金色首选。复用既有模块，避免重复实测。

查旧批次时可读[旧入口](history/AGENTS-before-control.md)和[完整进度记录](history/STATUS-before-control.md)。两份档案来自 1f4aae7，仅调整相对链接并增加归档提示。
