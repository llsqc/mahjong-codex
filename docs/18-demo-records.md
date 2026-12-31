# 第 20 批 · 展示牌谱 v1

总控冻结输入，七路开发可同时开始。依据 C# 验收提交 8c8abb0b5f6a7478911ecddc3d8e94384db5e1ed，使用 git show 8c8abb0:dotnet/src/Replay/SyntheticMatch.cs、Simulation.cs（同目录）、dotnet/src/GameState/Tracker.cs 和 Transitions.cs 只读核查。不得读写迁移会话工作树。044 为流程示例，须补 start_game.id=0，不照搬不完整的牌局或结算。仅作离线验证，不注册生产数据源。

## 传输

每场一个 UTF-8 无 BOM JSON 对象，禁止重复键。字段仅限 schema_version (整数 1)、synthetic (true)、match_id (唯一 ASCII 小写字母数字短横线，1–64 字符)、format (east_only 或 hanchan)、title (非空中文短标题)、theme (ordinary / defense / meld / placement / disagreement / special / random)、events (有序裸 MJAI event 对象数组)、final_scores (四个整数)、annotations (数组，可空)。不另加 events 外层字段。生成器用 random，精选库不用 random。无路径、账号、昵称、真实数据、未来牌山或对手暗牌。

events 顺序即 seq，从 1 开始。首项 {"type":"start_game","id":0}，后续 start_kyoku 至 end_kyoku，末项 {"type":"end_game"}。本人固定座 0。牌码按 089，字牌 E S W N P F C，赤五 5mr 5pr 5sr，其他三家起手各 13 个 ?，暗摸 ?。结算使用可见事件 deltas、供托和后续 scores，不能把结算再算两遍。首局各 25000，0 供托，终局结清。公开事件必须连续合法；生成器内部自行留有牌山和结算依据，不在牌谱泄漏暗牌。故障注入在旁路做，不破坏完整流。

每次回放使用独立 TableSession(TableSourceKind.AkagiLog, ...) 和模拟时钟，按 090 构造 WebRow(RowKind.MjaiEvent,1,seq,clock.Now,true,JsonSerializer.SerializeToElement(new {kind="mjai_event", @event=e}))。只传事件，Simulation(rows, session, match_id, format, clock)。稳定键 (match_id,seq) 对应触发事件，不能按牌名关联。复盘不触发在线决策。

annotations 每项必填 seq (1 起整数)、kind (highlight / decision / fault)、text (非空脱敏说明)，可选 akagi、codex、actual (各为简短中文动作字符串或 null)。由 120 单独生成，禁止写回 117。注释全为演示数据，不作为真实 AI 回复。缺据置空。118 的 partial 片段不属于完整牌谱。

## 20 场交付

文件与 match_id 一致。demo-01 至 05 东风普通，06 至 10 半庄普通；11–12 多家立直防守，13–14 副露，15–16 末局顺位，17–18 模拟分歧，19–20 特殊牌型与异常恢复。后五对奇数东风偶数半庄，各赛制共 10 场。至少 4/8 局且每局有本人决策，场内轮庄、手牌、结算、点数和连庄规则须自洽。每场有与事件关联的 highlight，分歧和恢复补 decision 或 fault。禁止重复主体换皮。优先保证真实可回放，未证实项目逐条单列。

## 依赖与交付

115–120 按既有 DONE 依赖并行独立测试。121 同时编写验收器，最终验收额外依赖 115–120 全部 DONE、20 场通过门禁、C# 逐条重放、错序和破损负对照。缺项不能计为通过。由总控按提交逐卡复核，121 最后集成。各卡测试文件名避免同名模块，跨卡可用 importlib 按绝对路径加载。使用 tests/TASK-NNN/ 作为测试工程目录，报告入口 reports/TASK-NNN/README.md。禁止依赖未提交的兄弟工作树。

## 桌面演示包复现

在总控仓库根目录运行 python -B scripts/export_demo_v1.py。固定 20 场由 117 提供，120 生成离线注释，115 校验，119 编码。导出到 scratch/demo-v1 前按 reports/TASK-121/demo-v1-hashes.json 核对，已变更副本不覆盖。只把导出目录复制到演示 EXE 旁，保持目录名。122–125 不进入此目录。
