# 任务总表

集成分支用 sync 同步已提交状态，手动改卡后用 refresh。实时跨路线状态用 python scripts/manage.py board --all 查看。

| 任务 | 优先级 | 状态 | 分工 | 依赖 |
|---|---|---|---|---|
| [TASK-001 管理仓库与开发入口](TASK-001.md) | P0 | DONE | - | - |
| [TASK-002 冻结首轮公共契约](TASK-002.md) | P0 | DONE | - | TASK-001 |
| [TASK-003 Codex 连接与延迟探针](TASK-003.md) | P0 | DONE | codex | TASK-002 |
| [TASK-004 Akagi 独立推理可行性](TASK-004.md) | P0 | DONE | akagi | TASK-002 |
| [TASK-005 Steam 窗口捕获与离线帧源](TASK-005.md) | P0 | DONE | capture | TASK-002 |
| [TASK-006 项目依赖与测试入口](TASK-006.md) | P0 | DONE | env | TASK-002 |
| [TASK-007 领域类型与快照校验](TASK-007.md) | P0 | DONE | domain | TASK-002 |
| [TASK-008 MJAI 逐巡回放](TASK-008.md) | P0 | DONE | replay | TASK-007 |
| [TASK-009 双路径耗时对照](TASK-009.md) | P0 | DONE | bench | TASK-003 TASK-004 TASK-008 |
| [TASK-010 分区定位与帧差](TASK-010.md) | P0 | DONE | regions | TASK-005 TASK-007 |
| [TASK-011 手牌与赤五识别](TASK-011.md) | P0 | BLOCKED | hand | TASK-010 |
| [TASK-012 公共牌桌识别](TASK-012.md) | P0 | BLOCKED | table | TASK-010 |
| [TASK-013 局况与操作时钟识别](TASK-013.md) | P0 | BLOCKED | hud | TASK-010 |
| [TASK-014 事件跟踪与恢复](TASK-014.md) | P0 | WAIT | - | TASK-011 TASK-012 TASK-013 |
| [TASK-015 赛制与终局状态机](TASK-015.md) | P0 | DONE | match | TASK-007 |
| [TASK-016 向听计算](TASK-016.md) | P0 | DONE | shanten | TASK-007 |
| [TASK-017 进张与可见余量](TASK-017.md) | P0 | DONE | ukeire | TASK-016 |
| [TASK-018 合法动作与振听](TASK-018.md) | P0 | DONE | actions | TASK-007 TASK-015 |
| [TASK-019 番符点数与役种](TASK-019.md) | P0 | DONE | scoring | TASK-007 TASK-015 |
| [TASK-020 基础防守事实](TASK-020.md) | P0 | DONE | defense | TASK-007 |
| [TASK-021 Akagi 适配器](TASK-021.md) | P0 | DONE | adapter | TASK-004 TASK-007 TASK-008 TASK-018 |
| [TASK-022 Codex 决策客户端](TASK-022.md) | P0 | DONE | client | TASK-003 TASK-007 TASK-018 |
| [TASK-023 深度模式调度](TASK-023.md) | P0 | DONE | scheduler | TASK-017 TASK-019 TASK-020 TASK-021 TASK-022 |
| [TASK-024 理由核验](TASK-024.md) | P0 | DONE | verifier | TASK-023 |
| [TASK-025 置顶悬浮窗](TASK-025.md) | P0 | DONE | overlay | TASK-006 TASK-007 |
| [TASK-026 识别调试视图](TASK-026.md) | P0 | WAIT | - | TASK-014 TASK-025 |
| [TASK-027 诊断与质量指标](TASK-027.md) | P0 | DONE | metrics | TASK-007 |
| [TASK-028 桌面主流程联调](TASK-028.md) | P0 | WAIT | - | TASK-009 TASK-014 TASK-015 TASK-024 TASK-025 TASK-026 TASK-027 TASK-042 TASK-043 TASK-044 TASK-045 TASK-046 TASK-047 TASK-048 TASK-049 TASK-052 TASK-055 TASK-056 TASK-060 TASK-062 TASK-067 TASK-072 |
| [TASK-029 便携包与依赖声明](TASK-029.md) | P0 | WAIT | - | TASK-028 TASK-050 TASK-051 TASK-057 TASK-063 TASK-069 TASK-071 TASK-078 TASK-101 TASK-102 |
| [TASK-030 Steam 双赛制验收与净机测试](TASK-030.md) | P0 | WAIT | - | TASK-029 TASK-053 TASK-054 TASK-064 TASK-065 TASK-070 TASK-100 TASK-103 |
| [TASK-031 后台摸牌预计算](TASK-031.md) | P1 | DONE | precompute | TASK-007 TASK-016 TASK-017 TASK-018 TASK-020 |
| [TASK-032 战略记忆与压缩](TASK-032.md) | P1 | DONE | memory | TASK-007 TASK-008 TASK-015 TASK-016 TASK-019 TASK-020 |
| [TASK-033 顺位收益计算](TASK-033.md) | P1 | DONE | rank | TASK-007 TASK-015 TASK-019 |
| [TASK-034 分家风险与打点区间](TASK-034.md) | P1 | DONE | risk | TASK-007 TASK-019 TASK-020 |
| [TASK-035 推荐牌高亮](TASK-035.md) | P1 | WAIT | - | TASK-030 |
| [TASK-036 对手画像](TASK-036.md) | P2 | WAIT | - | TASK-030 TASK-032 TASK-034 |
| [TASK-037 两巡搜索](TASK-037.md) | P2 | WAIT | - | TASK-030 TASK-031 TASK-058 TASK-061 |
| [TASK-038 风格与模式扩展](TASK-038.md) | P2 | WAIT | - | TASK-030 TASK-032 TASK-033 TASK-034 |
| [TASK-039 多布局与统计面板](TASK-039.md) | P2 | WAIT | - | TASK-035 |
| [TASK-040 逐巡对照复盘](TASK-040.md) | P2 | WAIT | - | TASK-039 TASK-059 TASK-062 |
| [TASK-041 离线训练与错题集](TASK-041.md) | P3 | WAIT | - | TASK-040 |
| [TASK-042 离线决策整合](TASK-042.md) | P0 | DONE | offline | TASK-023 TASK-027 TASK-031 TASK-032 TASK-033 TASK-034 |
| [TASK-043 本地性能压测](TASK-043.md) | P0 | DONE | latency | TASK-023 TASK-027 TASK-031 |
| [TASK-044 双赛制模拟整局回放](TASK-044.md) | P0 | DONE | simulation | TASK-008 TASK-015 TASK-018 TASK-023 TASK-027 TASK-032 |
| [TASK-045 缓存与决策调度整合](TASK-045.md) | P0 | DONE | reuse | TASK-023 TASK-031 TASK-042 TASK-043 |
| [TASK-046 复杂副露与振听回放](TASK-046.md) | P0 | DONE | melds | TASK-008 TASK-018 TASK-019 TASK-032 TASK-044 |
| [TASK-047 可核验的战略理由](TASK-047.md) | P0 | DONE | reasons | TASK-023 TASK-024 TASK-042 |
| [TASK-048 长时间运行稳定性](TASK-048.md) | P0 | DONE | soak | TASK-027 TASK-031 TASK-042 TASK-044 |
| [TASK-049 异常恢复与故障注入](TASK-049.md) | P0 | DONE | faults | TASK-021 TASK-022 TASK-023 TASK-027 TASK-042 |
| [TASK-050 手动输入离线体验版](TASK-050.md) | P0 | DONE | manual | TASK-017 TASK-018 TASK-020 TASK-042 TASK-045 TASK-047 |
| [TASK-051 Windows x64 EXE 预打包](TASK-051.md) | P0 | DONE | portable | TASK-006 TASK-042 TASK-047 |
| [TASK-052 本地配置管理](TASK-052.md) | P0 | DONE | settings | TASK-007 TASK-021 TASK-023 |
| [TASK-053 离线决策质量评估](TASK-053.md) | P0 | DONE | quality | TASK-015 TASK-018 TASK-020 TASK-033 TASK-034 TASK-044 TASK-046 TASK-047 |
| [TASK-054 长周期稳定性验证](TASK-054.md) | P0 | DONE | endurance | TASK-045 TASK-048 TASK-049 |
| [TASK-055 终局攻守与顺位决策增强](TASK-055.md) | P0 | DONE | endgame | TASK-015 TASK-018 TASK-019 TASK-033 TASK-034 TASK-053 |
| [TASK-056 过牌与特殊动作理由核验](TASK-056.md) | P0 | DONE | special | TASK-018 TASK-019 TASK-024 TASK-045 TASK-046 TASK-047 TASK-053 |
| [TASK-057 离线手动体验版升级](TASK-057.md) | P0 | DONE | practice | TASK-017 TASK-018 TASK-020 TASK-034 TASK-050 TASK-051 TASK-052 |
| [TASK-058 两巡搜索与牌形评估](TASK-058.md) | P1 | DONE | lookahead | TASK-016 TASK-017 TASK-018 TASK-031 TASK-043 |
| [TASK-059 决策复盘与错误分析](TASK-059.md) | P1 | DONE | reviewlog | TASK-007 TASK-008 TASK-023 TASK-027 TASK-042 TASK-044 TASK-049 |
| [TASK-060 终局策略接入决策调度器](TASK-060.md) | P0 | DONE | strategy | TASK-023 TASK-042 TASK-045 TASK-055 TASK-056 |
| [TASK-061 两巡搜索优化与后台缓存](TASK-061.md) | P1 | DONE | searchpool | TASK-016 TASK-017 TASK-031 TASK-043 TASK-058 |
| [TASK-062 决策生命周期复盘接入](TASK-062.md) | P0 | DONE | observer | TASK-023 TASK-027 TASK-042 TASK-044 TASK-049 TASK-059 |
| [TASK-063 离线体验版接入本机 Akagi](TASK-063.md) | P0 | DONE | localai | TASK-008 TASK-018 TASK-021 TASK-050 TASK-052 TASK-057 |
| [TASK-064 统一决策质量评估与跨模块回归](TASK-064.md) | P0 | DONE | evaluation | TASK-042 TASK-046 TASK-049 TASK-053 TASK-055 TASK-056 TASK-058 TASK-059 |
| [TASK-065 真实 Akagi 离线质量评估](TASK-065.md) | P0 | DONE | akagieval | TASK-018 TASK-021 TASK-053 TASK-055 TASK-063 TASK-064 |
| [TASK-066 Akagi 常驻进程优化](TASK-066.md) | P1 | DONE | resident | TASK-004 TASK-021 TASK-049 TASK-063 |
| [TASK-067 完整离线决策链路整合](TASK-067.md) | P0 | DONE | pipeline | TASK-021 TASK-042 TASK-056 TASK-060 TASK-061 TASK-062 TASK-063 |
| [TASK-068 Codex 决策输入压缩](TASK-068.md) | P1 | DONE | compact | TASK-007 TASK-022 TASK-032 TASK-056 TASK-060 |
| [TASK-069 自动化综合验收与发布检查](TASK-069.md) | P0 | DONE | releasecheck | TASK-051 TASK-057 TASK-063 TASK-064 |
| [TASK-070 真实 Codex 与 Akagi 限次联测](TASK-070.md) | P0 | BLOCKED | joint | TASK-009 TASK-021 TASK-022 TASK-023 TASK-056 TASK-060 TASK-062 TASK-067 |
| [TASK-071 体验版启用常驻 Akagi](TASK-071.md) | P0 | DONE | residentcli | TASK-021 TASK-050 TASK-052 TASK-057 TASK-063 TASK-066 |
| [TASK-072 统一体验版与桌面决策入口](TASK-072.md) | P0 | DONE | unified | TASK-023 TASK-042 TASK-056 TASK-060 TASK-061 TASK-062 TASK-066 TASK-067 TASK-068 |
| [TASK-073 Akagi 普通日志增量监听](TASK-073.md) | P0 | DONE | webtail | TASK-004 TASK-006 |
| [TASK-074 网页 MJAI 事件与牌局状态同步](TASK-074.md) | P0 | DONE | webstate | TASK-007 TASK-008 TASK-015 TASK-018 TASK-072 |
| [TASK-075 Akagi 参考动作与触发事件匹配](TASK-075.md) | P0 | DONE | webmatch | TASK-007 TASK-008 TASK-018 TASK-021 TASK-056 |
| [TASK-076 网页日志断线恢复与时效控制](TASK-076.md) | P0 | DONE | webguard | TASK-008 TASK-023 TASK-060 |
| [TASK-077 网页协同与统一决策入口集成](TASK-077.md) | P0 | DONE | webflow | TASK-023 TASK-056 TASK-060 TASK-062 TASK-067 TASK-072 |
| [TASK-078 网页协同五模块整链路验收](TASK-078.md) | P0 | BLOCKED | webcheck | TASK-073 TASK-074 TASK-075 TASK-076 TASK-077 |
| [TASK-079 工程与依赖基线](TASK-079.md) | P0 | DONE | cs-build | - |
| [TASK-080 行为基线与样本](TASK-080.md) | P0 | DONE | cs-fixtures | - |
| [TASK-081 领域模型和接口](TASK-081.md) | P0 | DONE | cs-domain | TASK-079 TASK-080 |
| [TASK-082 跨语言对照工具](TASK-082.md) | P0 | DONE | cs-parity | TASK-081 |
| [TASK-083 基础牌效](TASK-083.md) | P0 | DONE | cs-tiles | TASK-081 TASK-082 |
| [TASK-084 网页文件与同步](TASK-084.md) | P0 | DONE | cs-stream | TASK-081 TASK-082 |
| [TASK-085 本地引擎适配](TASK-085.md) | P0 | DONE | cs-worker | TASK-081 TASK-082 |
| [TASK-086 云端客户端](TASK-086.md) | P0 | DONE | cs-client | TASK-081 TASK-082 |
| [TASK-087 规则和计分](TASK-087.md) | P0 | DONE | cs-score | TASK-083 |
| [TASK-088 搜索与风险](TASK-088.md) | P0 | DONE | cs-search | TASK-083 |
| [TASK-089 事件和牌局状态](TASK-089.md) | P0 | DONE | cs-state | TASK-087 |
| [TASK-090 回放与诊断](TASK-090.md) | P0 | DONE | cs-replay | TASK-089 |
| [TASK-091 决策与校验](TASK-091.md) | P0 | DONE | cs-decision | TASK-088 TASK-089 |
| [TASK-092 网页建议匹配](TASK-092.md) | P0 | DONE | cs-match | TASK-084 TASK-089 |
| [TASK-093 网页离线闭环](TASK-093.md) | P0 | DONE | cs-web | TASK-086 TASK-091 TASK-092 |
| [TASK-094 设置与桌面外壳](TASK-094.md) | P0 | DONE | cs-shell | TASK-081 TASK-082 |
| [TASK-095 捕获和视觉边界](TASK-095.md) | P0 | DONE | cs-vision | TASK-081 TASK-082 |
| [TASK-096 Windows 应用组装](TASK-096.md) | P0 | DONE | cs-host | TASK-085 TASK-090 TASK-093 TASK-094 TASK-095 |
| [TASK-097 性能与回归验收](TASK-097.md) | P0 | DONE | cs-perf | TASK-096 TASK-206 TASK-209 TASK-217 |
| [TASK-098 打包与回退演练](TASK-098.md) | P0 | DONE | cs-bundle | TASK-097 |
| [TASK-099 实机与切换评审](TASK-099.md) | P0 | READY | - | TASK-098 |
| [TASK-100 网页特殊动作与复杂牌局回归](TASK-100.md) | P0 | DONE | webcases | TASK-018 TASK-046 TASK-056 TASK-074 TASK-075 |
| [TASK-101 网页决策与悬浮窗展示适配](TASK-101.md) | P0 | DONE | webpanel | TASK-025 TASK-047 TASK-062 TASK-072 TASK-077 |
| [TASK-102 Akagi 会话发现与只读连接](TASK-102.md) | P0 | DONE | webselect | TASK-052 TASK-073 TASK-076 |
| [TASK-103 网页长时回放与异常恢复压测](TASK-103.md) | P0 | DONE | websoak | TASK-048 TASK-049 TASK-054 TASK-073 TASK-074 TASK-075 TASK-076 TASK-077 |
| [TASK-104 Codex 会话预热与截止模拟](TASK-104.md) | P1 | DONE | mockwarm | TASK-022 TASK-023 TASK-060 TASK-068 |
| [TASK-105 复杂局面合成测试库](TASK-105.md) | P0 | DONE | casebook | TASK-046 TASK-055 TASK-100 |
| [TASK-106 网页组合故障事件库](TASK-106.md) | P0 | DONE | faultcases | TASK-075 TASK-076 TASK-100 TASK-103 |
| [TASK-107 离线决策质量对比](TASK-107.md) | P1 | DONE | qualitydelta | TASK-055 TASK-064 TASK-100 |
| [TASK-108 五秒响应预算分析](TASK-108.md) | P0 | DONE | latencybudget | TASK-068 TASK-103 TASK-104 |
| [TASK-109 配置异常与降级验收矩阵](TASK-109.md) | P1 | DONE | configmatrix | TASK-052 TASK-101 TASK-102 TASK-104 |
| [TASK-110 桌面 UI 与交互设计](TASK-110.md) | P0 | DONE | deskux | TASK-094 TASK-101 TASK-109 |
| [TASK-111 悬浮窗展示与撤销规范](TASK-111.md) | P0 | DONE | overlayux | TASK-094 TASK-101 TASK-108 |
| [TASK-112 Akagi 安装兼容性检查规范](TASK-112.md) | P0 | DONE | akagispec | TASK-085 TASK-102 TASK-109 |
| [TASK-113 Windows 便携发布准备](TASK-113.md) | P1 | DONE | portableplan | TASK-051 TASK-069 TASK-079 TASK-085 |
| [TASK-114 决策质量验收标准](TASK-114.md) | P1 | DONE | qualitygate | TASK-064 TASK-107 TASK-108 |
| [TASK-115 展示牌谱契约校验与索引](TASK-115.md) | P0 | DONE | recordschema | TASK-044 TASK-080 TASK-106 |
| [TASK-116 确定性牌山及合成比赛生成](TASK-116.md) | P0 | DONE | matchgen | TASK-044 TASK-046 TASK-105 |
| [TASK-117 20 场精选完整展示牌局](TASK-117.md) | P0 | DONE | showcase | TASK-044 TASK-046 TASK-105 TASK-106 TASK-107 |
| [TASK-118 特殊牌型与攻守主题补充库](TASK-118.md) | P1 | DONE | situations | TASK-046 TASK-100 TASK-105 |
| [TASK-119 合成牌谱导入导出与去重](TASK-119.md) | P1 | DONE | recordio | TASK-080 TASK-102 TASK-106 |
| [TASK-120 决策对比与复盘注释生成](TASK-120.md) | P0 | DONE | reviewnotes | TASK-064 TASK-107 TASK-110 TASK-111 TASK-114 |
| [TASK-121 展示牌谱整体验收与 C# 回放对照](TASK-121.md) | P0 | DONE | recordgate | TASK-044 TASK-080 TASK-105 TASK-106 TASK-114 |
| [TASK-122 荣和与放铳](TASK-122.md) | P1 | DONE | roncases | TASK-115 TASK-116 TASK-117 TASK-119 TASK-121 |
| [TASK-123 杠牌与岭上](TASK-123.md) | P1 | DONE | kancases | TASK-115 TASK-116 TASK-117 TASK-119 TASK-121 |
| [TASK-124 流局与连庄](TASK-124.md) | P1 | DONE | drawcases | TASK-115 TASK-116 TASK-117 TASK-119 TASK-121 |
| [TASK-125 延长赛与终局顺位](TASK-125.md) | P1 | DONE | extracases | TASK-115 TASK-116 TASK-117 TASK-119 TASK-121 |
| [TASK-200 V3.1 主题、麻将牌组件与展示数据契约](TASK-200.md) | P0 | DONE | cs-theme | TASK-096 |
| [TASK-201 V3.1 主面板与对局助手](TASK-201.md) | P0 | DONE | cs-panel | TASK-200 |
| [TASK-202 V3.1 悬浮窗与自动切换](TASK-202.md) | P0 | DONE | cs-overlay | TASK-200 |
| [TASK-203 V3.1 三家危险度、候选与 AI 分歧](TASK-203.md) | P0 | DONE | cs-evidence | TASK-200 |
| [TASK-204 V3.1 设置、透明度与快捷键](TASK-204.md) | P0 | DONE | cs-preferences | TASK-200 |
| [TASK-205 V3.1 逐巡复盘](TASK-205.md) | P0 | DONE | cs-history | TASK-200 |
| [TASK-206 V3.1 数据接线与整体离线验收](TASK-206.md) | P0 | DONE | cs-ui | TASK-201 TASK-202 TASK-203 TASK-204 TASK-205 |
| [TASK-207 桌面演示牌谱加载](TASK-207.md) | P0 | DONE | cs-library | TASK-206 |
| [TASK-208 桌面 V3.1 播放器](TASK-208.md) | P0 | DONE | cs-player | TASK-206 |
| [TASK-209 桌面演示接线与本机交付](TASK-209.md) | P0 | DONE | cs-delivery | TASK-207 TASK-208 |
| [TASK-210 牌面矢量与主题](TASK-210.md) | P0 | DONE | cs-art | TASK-209 |
| [TASK-211 正式对局助手主页](TASK-211.md) | P0 | DONE | cs-home | TASK-209 |
| [TASK-212 独立悬浮窗还原](TASK-212.md) | P0 | DONE | cs-float | TASK-209 |
| [TASK-213 偏好页还原](TASK-213.md) | P0 | DONE | cs-options | TASK-209 |
| [TASK-214 复盘页还原](TASK-214.md) | P0 | DONE | cs-review | TASK-209 |
| [TASK-215 建议与三家风险双卡](TASK-215.md) | P0 | DONE | cs-cards | TASK-209 |
| [TASK-216 正式主页演示控制器](TASK-216.md) | P0 | DONE | cs-sim | TASK-209 |
| [TASK-217 正式主页入口与实窗验收](TASK-217.md) | P0 | DONE | cs-render | TASK-210 TASK-211 TASK-212 TASK-213 TASK-214 TASK-215 TASK-216 |
| [TASK-218 正式运行模式与共享接口](TASK-218.md) | P0 | DONE | cs-modes | TASK-096 TASK-217 TASK-098 |
| [TASK-219 Akagi 日志发现与会话绑定](TASK-219.md) | P0 | DONE | cs-discover | TASK-218 TASK-084 TASK-102 |
| [TASK-220 Codex 标准流进程通信适配](TASK-220.md) | P0 | DONE | cs-pipe | TASK-086 |
| [TASK-221 预热复用与故障恢复](TASK-221.md) | P0 | DONE | cs-warm | TASK-220 TASK-104 |
| [TASK-222 特殊动作及双赛制对照](TASK-222.md) | P0 | DONE | cs-special | TASK-087 TASK-089 TASK-092 TASK-100 TASK-105 |
| [TASK-223 实时牌局生命周期](TASK-223.md) | P0 | DONE | cs-lifecycle | TASK-219 TASK-093 |
| [TASK-224 五秒响应预算与降级](TASK-224.md) | P0 | DONE | cs-budget | TASK-218 TASK-091 TASK-108 |
| [TASK-225 正式主面板与悬浮窗接线](TASK-225.md) | P0 | DONE | cs-liveui | TASK-223 TASK-101 TASK-217 |
| [TASK-226 复杂合成日志回放](TASK-226.md) | P0 | DONE | cs-longlog | TASK-222 TASK-103 TASK-106 |
| [TASK-227 离线整体装配与验收](TASK-227.md) | P0 | DONE | cs-accept | TASK-221 TASK-224 TASK-225 TASK-226 TASK-121 |
| [TASK-228 便携 EXE 离线交付](TASK-228.md) | P0 | DONE | cs-portable | TASK-227 TASK-098 TASK-113 |
| [TASK-229 合成对局逐巡游标](TASK-229.md) | P0 | DONE | cs-cursor | TASK-228 |
| [TASK-230 验证中心指定窗口帧源](TASK-230.md) | P0 | DONE | cs-feed | TASK-005 |
| [TASK-300 离线视觉证据配对与复验准备](TASK-300.md) | P0 | DONE | vis-compare | - |
| [TASK-301 验证中心布局与 DPI 离线检查](TASK-301.md) | P0 | DONE | vis-dpi | TASK-300 |
| [TASK-400 完整离线对局存档与复盘重开](TASK-400.md) | P0 | DONE | feat-journal | TASK-228 |
| [TASK-401 验证中心合成会话记录与重放](TASK-401.md) | P0 | DONE | feat-validation | TASK-400 |
| [TASK-402 离线对局历史、指定重开与单条交换](TASK-402.md) | P0 | DONE | feat-history | TASK-400 |
| [TASK-403 练习桌本人舍牌与参考复盘](TASK-403.md) | P0 | DONE | feat-practice | TASK-402 |
| [TASK-404 练习复盘逐巡证据与局况存档](TASK-404.md) | P0 | DONE | feat-evidence | TASK-403 |
| [TASK-405 练习复盘缺失原因与纯文本牌图](TASK-405.md) | P0 | DONE | feat-tiles | TASK-404 |
| [TASK-406 练习桌完整操作窗口与规则状态](TASK-406.md) | P0 | DONE | feat-operations | - |
| [TASK-407 练习桌未完成对局独立检查点](TASK-407.md) | P0 | DONE | feat-checkpoint | TASK-405 |
| [TASK-408 检查点核对与整场复盘合档](TASK-408.md) | P0 | DONE | feat-recovery | TASK-407 |
| [TASK-409 Codex 双通道异步推理与过期控制](TASK-409.md) | P0 | DONE | feat-409 | - |
| [TASK-410 当前与上一巡建议并存](TASK-410.md) | P0 | DONE | feat-410 | - |
| [TASK-411 联合推理失败排查与持续接收](TASK-411.md) | P0 | DONE | feat-411 | - |
| [TASK-412 练习按实际操作结束决策](TASK-412.md) | P0 | DONE | feat-412 | - |
| [TASK-413 第四阶段中期三词查阅与双巡联通](TASK-413.md) | P0 | DONE | feat-413 | TASK-412 |
| [TASK-414 第32批分析正文排版与本巡标题](TASK-414.md) | P0 | DONE | feat-414 | TASK-413 TASK-503 |
| [TASK-415 第33批 M1 麻将知识库与复盘文案](TASK-415.md) | P0 | DONE | feat-415 | TASK-414 |
| [TASK-416 第34批 文案收尾及现有知识库复审](TASK-416.md) | P0 | DONE | feat-416 | TASK-415 |
| [TASK-417 第35批 逐巡复盘标题尾部短语换行](TASK-417.md) | P0 | DONE | feat-417 | TASK-416 |
| [TASK-500 离线整场播放与复盘](TASK-500.md) | P0 | DONE | desktop500 | TASK-228 |
| [TASK-501 独立中文验证中心与合成宿主](TASK-501.md) | P0 | DONE | desktop501 | - |
| [TASK-502 图形练习牌面与复盘标记](TASK-502.md) | P0 | DONE | desktop502 | - |
| [TASK-503 中期对比区建议、分歧、试打与风险说明](TASK-503.md) | P0 | DONE | desktop503 | - |
| [TASK-504 知识库牌组、支付表和同巡比较 M1](TASK-504.md) | P0 | DONE | desktop504 | - |
| [TASK-505 桌面比较及顺位文案终审](TASK-505.md) | P0 | DONE | desktop505 | TASK-504 |
| [TASK-600 冻结合成对局事件源](TASK-600.md) | P0 | DONE | frozen600 | - |
| [TASK-601 合成牌桌像素分析与拒识](TASK-601.md) | P0 | DONE | vision601 | - |
| [TASK-602 练习桌事件处理与本人舍牌记录](TASK-602.md) | P0 | DONE | practice602 | - |
| [TASK-603 练习桌同巡参考证据与首显回执](TASK-603.md) | P0 | DONE | evidence603 | TASK-602 |
| [TASK-604 练习桌当巡未匹配原因](TASK-604.md) | P0 | DONE | miss604 | TASK-603 |
| [TASK-605 练习桌 MJAI 操作匹配与投影](TASK-605.md) | P0 | DONE | ops605 | TASK-604 |
| [TASK-606 练习桌完整前缀恢复与响应隔离](TASK-606.md) | P0 | DONE | reconnect606 | TASK-605 |
| [TASK-607 练习桌局间恢复与结算连续性](TASK-607.md) | P0 | DONE | between607 | TASK-606 |
| [TASK-700 离线整场验收工具与故障回归](TASK-700.md) | P0 | DONE | qa-700 | - |
| [TASK-701 验证中心合成会话独立验收工具](TASK-701.md) | P0 | DONE | qa-701 | - |
| [TASK-702 跨进程复盘与存档可靠性自动化](TASK-702.md) | P0 | DONE | qa-702 | TASK-700 |
| [TASK-703 双赛制练习桌操作样本与离线回归](TASK-703.md) | P0 | DONE | qa-703 | - |
| [TASK-704 双赛制长局重连样本与负例自检](TASK-704.md) | P0 | DONE | qa-704 | - |
| [TASK-705 双赛制局间恢复与提前建议样本](TASK-705.md) | P0 | DONE | qa-705 | - |
| [TASK-706 纯净克隆一键构建本地统一日志版候选](TASK-706.md) | P0 | DONE | qa-706 | - |
| [TASK-707 统一日志版许可隐私与本地发行验收](TASK-707.md) | P0 | DONE | qa-707 | TASK-706 |
| [TASK-708 中文项目首页与初次使用指南](TASK-708.md) | P0 | DONE | qa-708 | TASK-707 |
| [TASK-709 发行候选离线复建和静态验收](TASK-709.md) | P0 | DONE | qa-709 | TASK-708 |
| [TASK-710 统一版预发布版本和发行前核验](TASK-710.md) | P0 | DONE | qa-710 | TASK-709 |
| [TASK-711 轻量版预发布构建与匿名署名](TASK-711.md) | P0 | DONE | qa-711 | TASK-710 |
