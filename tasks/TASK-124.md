# TASK-124 流局与连庄

状态 REVIEW
优先级 P1
模块 replay
依赖 TASK-115 TASK-116 TASK-117 TASK-119 TASK-121
工作树 drawcases

## 范围与目标
第二十一批 control，规划 drawcases。Windows x64，Python 3.13 标准库离线合成测试，非生产。依据 docs/18-demo-records.md 扩充荒牌流局、听牌罚符、庄家听牌连庄及未听轮庄、供托跨局。目标至少四场独立完整合成比赛，东风和半庄各至少两场。使用 tests/TASK-124/matches/complex-124-NN.json，theme 为 random，场景说明另附报告。复用已验收工具，禁止修改原始20场。提供确定性生成器、局内依据和正反例，验证可见性、动作顺序、轮庄、结算、唯一性，逐场通过115校验、119编解码、121 bridge.replay 固定090离线回放并检查无错误及快照数。遇契约不支持须报告可复现缺口，禁止放宽校验或以片段充数。

## 边界与交付
独占 tests/TASK-124/、reports/TASK-124/README.md、本卡和 progress/handoffs/TASK-124.md。只读已合入依赖，禁止改生产代码、其他任务、总表和迁移树。仅合成数据，无实机、捕获、真实日志、外网、账户、模型或推理。禁止全局测试、推送或发布。
python -B -m unittest discover -s tests/TASK-124 -v 零跳过。交接列命令、场次、未覆盖项。开发者提交 REVIEW 后停写，项目总控验收。

## 交付进度
四场完整合成比赛共 31 局，27 局荒牌。本卡 5 项测试通过，零跳过。115、119 及固定 090 离线回放通过，4173 个快照。详见 reports/TASK-124/README.md 与 progress/handoffs/TASK-124.md，待总控验收。
