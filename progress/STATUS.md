# 项目进度 · 统一开发与发行仓库

[总控交接](../CONTROL.md)记录当前工作树和同步差异。[下一步](NEXT.md)只列待确认事项。以下按源码版本区分证据。

[原仓库](https://github.com/llsqc/mahjong-codex) 已通过 [PR #10](https://github.com/llsqc/mahjong-codex/pull/10) 合入第36–41批开发记录（80a4b0c），[RC1 下载](https://github.com/llsqc/mahjong-codex/releases/tag/v0.1.0-rc.1)已匿名复核。RC1 继续使用构建时的独立源码标签和原始附件，保留 main 的完整历史。

临时仓已归档。历史首发记录如下。

[llsqc/MahjongCodex](https://github.com/llsqc/MahjongCodex) 已公开发布 [Lite v0.1.0-rc.1 预发布版](https://github.com/llsqc/MahjongCodex/releases/tag/v0.1.0-rc.1)。标签固定在独立匿名根 b6b5641，公开 main 92f421e 仅追加下载文档。GitHub 识别 Apache-2.0。匿名访问下载 ZIP 和摘要文件均与本地一致，未签名。

第41批 [TASK-711](../reports/TASK-711/README.md) 已完成自有部分 Apache-2.0 署名和 apphost 声明。[本次构建记录](../reports/TASK-711/RELEASE-DRAFT.md)为 Lite v0.1.0-rc.1 本地候选 3，需另装 .NET 10 桌面运行时。[一级复验](../management/reviews/control/TASK-711/097713d17b33eb7770970c4d7b70c99c8f07d019.md)通过匿名重建、隔离启动与查词。当时未签名、待授权。

第40批 [TASK-710](../reports/TASK-710/README.md) 统一为 v0.1.0-rc.1 本地候选 2。[一级复核](../management/reviews/control/TASK-710/1efc61275e9fa3361b44f0ae8c14c4b819e9bc60.md)记录独立匿名源码、两次复建、签名与查词。[当时的便携包](../reports/TASK-710/RELEASE-DRAFT.md)保留回退。未签名、未批准发布。

第39批 [TASK-709](../reports/TASK-709/README.md) 使用 553544e 离线构建，独立复建逐文件一致。[一级开窗与回退记录](../management/reviews/control/TASK-709/80fdbca3b0eeb5181f8f7e7466f15d6d6b7ef2d7.md)覆盖查词、合成练习、复盘和跨目录回退。[发行草稿](../reports/TASK-709/RELEASE-DRAFT.md)仅供本地评审。未改产品，未公开。

第38批 [TASK-708](../management/reviews/control/TASK-708/DEV38.md) 本地验收通过。[首页](../README.md)和[使用指南](../docs/usage.md)以本人四人 AI 练习为范围，补充合成复盘图、贡献与反馈模板、未发布变更记录。未改应用或候选包，未向 GitHub 推送。

第37批 [TASK-707](../reports/TASK-707/README.md) 本地验收通过。[许可范围](../NOTICE)、[第三方组件](../THIRD_PARTY_NOTICES.md)、[隐私](../PRIVACY.md)、[发行流程](../RELEASE.md)及 Apache-2.0 正文随统一版交付。[一级复核](../management/reviews/control/TASK-707/DEV37.md)确认 526 项，未推送或发布。

第36批 [TASK-706](../reports/TASK-706/README.md) 在本地完成 [Windows x64 一键构建](../migration/package/Build.md)。构建入口、依赖缓存、dist 和历史归档分离。未改产品功能，尚未推送。线上空缓存及离线复建范围见[一级验收](../management/reviews/control/TASK-706/b9842189d9ea024be64d1c3838df482721e2dee6.md)。

第35批 [TASK-417](../reports/TASK-417/README.md) 已完成。当前本地版本为 Batch35-ReviewTitle-1。1120宽复盘标题按完整末句换行，保留原统计和字号。[视觉](../management/reviews/visual/TASK-417/e15bd2d15e48b17c6cf09d4a36677cf941e29a26.md)及[质量](../management/reviews/qa/TASK-417/e15bd2d15e48b17c6cf09d4a36677cf941e29a26.md)复验通过。ZIP SHA-256 `D336DECE6D34A95C79A02D52C2D5B24A2369A4889837A64D89FC09188025C4BD`。

第34批[最终验收](../docs/copy-final-review.md)已完成，使用 Batch34-Copy-Final-3。70项文案全部结清，74词统一复审。无新增词条、功能或远端发布。

第33批[中期检查](../docs/knowledge-m1-review.md)使用 Batch33-Knowledge-M1-2，可独立回退。TASK-415 和 TASK-504 本轮已合入。两入口仅把实时段纳入提示异常，全部舍牌保留重建段。

第32批版本为 Batch32-Layout-1。TASK-414 已在 c2c418c 整合，修复推荐标题重复及分析正文数字单位断行，见[第32批验收](../docs/layout-review.md)。

第31批为 Batch31-Readability-2。业务整合 0477240，TASK-413 与 503 已完成。未连接时从对局助手或逐巡复盘打开七类 49 项麻将知识库，练习中可点术语查看简释。文案调整覆盖建议、分歧、三家风险、试打、复盘、设置和异常提示。[交付与验收](../docs/full-delivery-review.md)记录校验值、截图、限制和回退。

## 现在能做什么

用户入口为 MahjongCodex.exe，保留整个便携目录。对局助手面向本人四人 AI 练习桌，支持东风与半庄。选择原版 Akagi 正在写入的会话，确认后等开局，只分析新追加的一场。逐巡复盘读取本目录保存的练习。详见[操作说明](../migration/package/Unified.txt)。

| 版本 | 已有内容 | 验收边界 |
|---|---|---|
| 217、218–228 | 桌面演示、20 场样本和双模式离线基线 | [228 报告](../reports/TASK-228/README.md)仅用于旧版回归 |
| 第23–27批 | 网页接入、操作识别、重连、存档与联合分析的阶段工作 | [历次进度](../docs/history/STATUS-before-control.md)可追查当时报告 |
| 第28–30批至 PR #5 | 引擎独立化、单入口、正式主界面和 ChromeReader 方案 | [第30批报告](../reports/batch30/README.md)对应此前路线 |
| 961a87a | 正式入口切回原版 Akagi 追加日志与模型参考 | 需按日志版核验构建与连接 |
| 865d007 | 先显示 Akagi，异步补充 Codex，保留上一巡文字 | 已离线复现第一次本人出牌即取消 |
| 6e12cd2 | [409 推理](../reports/TASK-409/verification.md)与[410 展示](../reports/TASK-410/check.md)支持两巡并行 | 91 项决策测试、CheckJoint 基础及 7 个分支、4 组离屏 WPF 和一级独立延迟乱序探针通过 |
| 3f542e8 | TASK-411、412 原版日志练习按操作保留建议，双通道预热完成才就绪 | [推理独验](../management/reviews/control/TASK-411/a7d1bb2f0276804f511ebf85637adc9483f36cc3.md)与[视觉独验](../management/reviews/visual/TASK-412/7f4d6e66acce2e899f43c70e516dfbc776d570e2.md)通过，总控未对新版追加实发 |

本机 Batch30-Action-1 归档 SHA256 为 EB9999342F44703434829BAB54D7300E0834734C56F72BDB93BBCF1FA9E0FF23。523 项文件校验通过。旧包一次授权合成诊断在发送前失败，未重试。

前版本 Batch30-TwoTurns-1 用 Build.ps1 -Task228 -Unified 构建，归档 SHA256 为 79E848A50BE64F31B42EA6C9ED2E6B7F437C1290F73DDAFE04AF21110C258D5B。总控复核见[推理](../management/reviews/control/TASK-409/909681d0af966b63804b3b635ce747dec7480934.md)和[视觉](../management/reviews/visual/TASK-410/c99d74dd9348797bb91ed4a22d14762ec20538d8.md)。未覆盖 125% 全量视觉回归。

## 仍未确认

用户反馈 Action-1 本机试用暂未发现问题。当前日志版尚缺本次可核实的完整对局与联合分析验收证据。旧版测试、离线模拟、源码存在均不能证明当前实机通过。任务状态按总控树的 python -B scripts/manage.py board --all 查询，冻结按 [workflow.json](../management/workflow.json) 核对。不要从历史 DONE 数量推算产品完成率。
