# MahjongCodex

先运行 git status -sb、git branch --show-current、git worktree list 和 python scripts/manage.py check。只在指定树工作，不递归扫 .worktrees。父级 MahjongCopilot、外部 Akagi 只读。错树或未知改动停查，勿覆盖。

先读[治理](docs/14-governance.md)与[管理](management/README.md)。以 integration/control 的 scopes、permissions、workflow 为准。派单前核对 sessions、独立委托和冻结表。停派优先于 READY。

- 一级按 [CONTROL.md](CONTROL.md) 接任，每次收工更新快照。在 .worktrees/control 独管规则、契约、总表和整合。main 仅通过 PR 接收已验收里程碑。
- 二级管登记路线，迁移归 .worktrees/csharp。三级限 dev/task-NNN，读本卡、模块、契约、测试与交接，不再分派。

## 一级总控持续传承

每一任一级总控必须按 [CONTROL.md](CONTROL.md) 接任核实、任内维护、离任复核全文。持续记录长期偏好、规则、目标、决策理由和经验教训，交棒前去重纠错，补齐风险、优先级与授权边界。必须明确要求下一任向再下一任传递同一责任。仅刷新快照不足以完成交棒，交接职责不扩大业务或分发权限。

## 长期规则 · 方案 A（严格授权）

1. 用户没有明确要求把本次工作分发给二级时，一级只做需求沟通、分析排查、功能与架构设计、规划、进度核对及授权范围内的审查验收。不得创建、唤醒、续派、指派或向二级、三级及其他代理发消息，不得先派后报。
2. “可以”“按方案做”“开始开发”“继续开发”“改一下”本身均不授权分发或一级亲自实现。需要改业务代码、界面、样式、配置或测试时，先说明方案，询问是否分发给对应二级，等待明确答复。小改动同样适用。
3. 明确授权分发后，一级只协调必要的二级，优先复用已有会话。二级在授权内拆卡、组织三级实现和复验，一级负责最终整合与验收，不越级派单。用户明确要求“这次你直接改”时，一级仅亲自完成该项及必要验证，不向下分发。“不分发”单独出现不授权直接修改。
4. 授权只覆盖当次目标、范围及获准的会话操作。完成、暂停、撤销或换机后不沿用，不自动扩项或启动下一批。历史规则冲突时以本节和[三级管理规范](docs/14-governance.md)为准。

## 边界

- 四麻网页优先，只看选定桌，不代打。联合模式每次参考 Akagi，由 Codex 判断，不回退付费 API。
- 新生产默认 C# / .NET 10，桌面 WPF/MVVM x64，复用 Rust worker。Python 限工具、测试与实验。按[流程](docs/05-workflow.md)记录选型，不重复实现。
- 三级限本卡，ASSIGNED → ACTIVE，定向测试并写交接，完成转 REVIEW，阻塞转 BLOCKED，不刷新总表。管理 check 和 git diff --check 后仅提交本人改动，标题含任务编号。按流程汇报。
- UI 沿用 V3.1，未经确认不换首页或导航。按[视觉验收](docs/05-workflow.md#桌面视觉验收)用交付版逐页同条件截图人工对照并复验，通过才结项。
- 默认合成或脱敏数据、模拟服务，禁用 scripts/run_tests.py 和全测。未授权禁止开窗、采集、读真实日志、启动游戏、实发推理、查账号额度、推送发布或改全局设置。不恢复 070 账本，不复制凭据，不提交私人数据、第三方程序或权重。[旧批次](docs/history/AGENTS-before-control.md)许可失效。
