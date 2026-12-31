# csharp 路线看板

集成分支用 sync 同步已提交状态，手动改卡后用 refresh。实时跨路线状态用 python scripts/manage.py board --all 查看。

| 任务 | 优先级 | 状态 | 分工 | 依赖 |
|---|---|---|---|---|
| [TASK-079 工程与依赖基线](../../tasks/TASK-079.md) | P0 | DONE | cs-build | - |
| [TASK-080 行为基线与样本](../../tasks/TASK-080.md) | P0 | DONE | cs-fixtures | - |
| [TASK-081 领域模型和接口](../../tasks/TASK-081.md) | P0 | DONE | cs-domain | TASK-079 TASK-080 |
| [TASK-082 跨语言对照工具](../../tasks/TASK-082.md) | P0 | DONE | cs-parity | TASK-081 |
| [TASK-083 基础牌效](../../tasks/TASK-083.md) | P0 | DONE | cs-tiles | TASK-081 TASK-082 |
| [TASK-084 网页文件与同步](../../tasks/TASK-084.md) | P0 | DONE | cs-stream | TASK-081 TASK-082 |
| [TASK-085 本地引擎适配](../../tasks/TASK-085.md) | P0 | DONE | cs-worker | TASK-081 TASK-082 |
| [TASK-086 云端客户端](../../tasks/TASK-086.md) | P0 | DONE | cs-client | TASK-081 TASK-082 |
| [TASK-087 规则和计分](../../tasks/TASK-087.md) | P0 | DONE | cs-score | TASK-083 |
| [TASK-088 搜索与风险](../../tasks/TASK-088.md) | P0 | DONE | cs-search | TASK-083 |
| [TASK-089 事件和牌局状态](../../tasks/TASK-089.md) | P0 | DONE | cs-state | TASK-087 |
| [TASK-090 回放与诊断](../../tasks/TASK-090.md) | P0 | DONE | cs-replay | TASK-089 |
| [TASK-091 决策与校验](../../tasks/TASK-091.md) | P0 | DONE | cs-decision | TASK-088 TASK-089 |
| [TASK-092 网页建议匹配](../../tasks/TASK-092.md) | P0 | DONE | cs-match | TASK-084 TASK-089 |
| [TASK-093 网页离线闭环](../../tasks/TASK-093.md) | P0 | DONE | cs-web | TASK-086 TASK-091 TASK-092 |
| [TASK-094 设置与桌面外壳](../../tasks/TASK-094.md) | P0 | DONE | cs-shell | TASK-081 TASK-082 |
| [TASK-095 捕获和视觉边界](../../tasks/TASK-095.md) | P0 | DONE | cs-vision | TASK-081 TASK-082 |
| [TASK-096 Windows 应用组装](../../tasks/TASK-096.md) | P0 | DONE | cs-host | TASK-085 TASK-090 TASK-093 TASK-094 TASK-095 |
| [TASK-097 性能与回归验收](../../tasks/TASK-097.md) | P0 | DONE | cs-perf | TASK-096 TASK-206 TASK-209 TASK-217 |
| [TASK-098 打包与回退演练](../../tasks/TASK-098.md) | P0 | DONE | cs-bundle | TASK-097 |
| [TASK-099 实机与切换评审](../../tasks/TASK-099.md) | P0 | READY | - | TASK-098 |
| [TASK-200 V3.1 主题、麻将牌组件与展示数据契约](../../tasks/TASK-200.md) | P0 | DONE | cs-theme | TASK-096 |
| [TASK-201 V3.1 主面板与对局助手](../../tasks/TASK-201.md) | P0 | DONE | cs-panel | TASK-200 |
| [TASK-202 V3.1 悬浮窗与自动切换](../../tasks/TASK-202.md) | P0 | DONE | cs-overlay | TASK-200 |
| [TASK-203 V3.1 三家危险度、候选与 AI 分歧](../../tasks/TASK-203.md) | P0 | DONE | cs-evidence | TASK-200 |
| [TASK-204 V3.1 设置、透明度与快捷键](../../tasks/TASK-204.md) | P0 | DONE | cs-preferences | TASK-200 |
| [TASK-205 V3.1 逐巡复盘](../../tasks/TASK-205.md) | P0 | DONE | cs-history | TASK-200 |
| [TASK-206 V3.1 数据接线与整体离线验收](../../tasks/TASK-206.md) | P0 | DONE | cs-ui | TASK-201 TASK-202 TASK-203 TASK-204 TASK-205 |
| [TASK-207 桌面演示牌谱加载](../../tasks/TASK-207.md) | P0 | DONE | cs-library | TASK-206 |
| [TASK-208 桌面 V3.1 播放器](../../tasks/TASK-208.md) | P0 | DONE | cs-player | TASK-206 |
| [TASK-209 桌面演示接线与本机交付](../../tasks/TASK-209.md) | P0 | DONE | cs-delivery | TASK-207 TASK-208 |
| [TASK-210 牌面矢量与主题](../../tasks/TASK-210.md) | P0 | DONE | cs-art | TASK-209 |
| [TASK-211 正式对局助手主页](../../tasks/TASK-211.md) | P0 | DONE | cs-home | TASK-209 |
| [TASK-212 独立悬浮窗还原](../../tasks/TASK-212.md) | P0 | DONE | cs-float | TASK-209 |
| [TASK-213 偏好页还原](../../tasks/TASK-213.md) | P0 | DONE | cs-options | TASK-209 |
| [TASK-214 复盘页还原](../../tasks/TASK-214.md) | P0 | DONE | cs-review | TASK-209 |
| [TASK-215 建议与三家风险双卡](../../tasks/TASK-215.md) | P0 | DONE | cs-cards | TASK-209 |
| [TASK-216 正式主页演示控制器](../../tasks/TASK-216.md) | P0 | DONE | cs-sim | TASK-209 |
| [TASK-217 正式主页入口与实窗验收](../../tasks/TASK-217.md) | P0 | DONE | cs-render | TASK-210 TASK-211 TASK-212 TASK-213 TASK-214 TASK-215 TASK-216 |
| [TASK-218 正式运行模式与共享接口](../../tasks/TASK-218.md) | P0 | DONE | cs-modes | TASK-096 TASK-217 TASK-098 |
| [TASK-219 Akagi 日志发现与会话绑定](../../tasks/TASK-219.md) | P0 | DONE | cs-discover | TASK-218 TASK-084 TASK-102 |
| [TASK-220 Codex 标准流进程通信适配](../../tasks/TASK-220.md) | P0 | DONE | cs-pipe | TASK-086 |
| [TASK-221 预热复用与故障恢复](../../tasks/TASK-221.md) | P0 | DONE | cs-warm | TASK-220 TASK-104 |
| [TASK-222 特殊动作及双赛制对照](../../tasks/TASK-222.md) | P0 | DONE | cs-special | TASK-087 TASK-089 TASK-092 TASK-100 TASK-105 |
| [TASK-223 实时牌局生命周期](../../tasks/TASK-223.md) | P0 | DONE | cs-lifecycle | TASK-219 TASK-093 |
| [TASK-224 五秒响应预算与降级](../../tasks/TASK-224.md) | P0 | DONE | cs-budget | TASK-218 TASK-091 TASK-108 |
| [TASK-225 正式主面板与悬浮窗接线](../../tasks/TASK-225.md) | P0 | DONE | cs-liveui | TASK-223 TASK-101 TASK-217 |
| [TASK-226 复杂合成日志回放](../../tasks/TASK-226.md) | P0 | DONE | cs-longlog | TASK-222 TASK-103 TASK-106 |
| [TASK-227 离线整体装配与验收](../../tasks/TASK-227.md) | P0 | DONE | cs-accept | TASK-221 TASK-224 TASK-225 TASK-226 TASK-121 |
| [TASK-228 便携 EXE 离线交付](../../tasks/TASK-228.md) | P0 | DONE | cs-portable | TASK-227 TASK-098 TASK-113 |
| [TASK-229 合成对局逐巡游标](../../tasks/TASK-229.md) | P0 | DONE | cs-cursor | TASK-228 |
| [TASK-230 验证中心指定窗口帧源](../../tasks/TASK-230.md) | P0 | ASSIGNED | cs-feed | TASK-005 |
