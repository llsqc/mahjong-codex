# TASK-123 杠牌与岭上

状态 REVIEW
优先级 P1
模块 replay
依赖 TASK-115 TASK-116 TASK-117 TASK-119 TASK-121
工作树 kancases

## 范围与目标
第二十一批 control，规划 kancases。Windows x64，Python 3.13 标准库离线合成测试，非生产。依据 docs/18-demo-records.md 扩充暗杠、大明杠、加杠，验证岭上补摸、宝牌与牌数守恒。目标至少四场独立完整合成比赛，东风和半庄各至少两场。使用 tests/TASK-123/matches/complex-123-NN.json，theme 为 random，场景说明另附报告。复用已验收工具，禁止修改原始20场。提供确定性生成器、局内依据和正反例，验证可见性、动作顺序、轮庄、结算、唯一性，逐场通过115校验、119编解码、121 bridge.replay 固定090离线回放并检查无错误及快照数。遇契约不支持须报告可复现缺口，禁止放宽校验或以片段充数。

## 边界与交付
独占 tests/TASK-123/、reports/TASK-123/README.md、本卡和 progress/handoffs/TASK-123.md。只读已合入依赖，禁止改生产代码、其他任务、总表和迁移树。仅合成数据，无实机、捕获、真实日志、外网、账户、模型或推理。禁止全局测试、推送或发布。
python -B -m unittest discover -s tests/TASK-123 -v 零跳过。交接列命令、场次、未覆盖项。开发者提交 REVIEW 后停写，项目总控验收。

## 开发进度
四场 24 局通过 115、119 与 121 固定 090 离线回放，1396 个快照齐全，三类杠各四次，12 次补摸均产生完整决策。自测 4 项通过，零跳过。局内依据及未测项见 reports/TASK-123/README.md，交接见 progress/handoffs/TASK-123.md。
