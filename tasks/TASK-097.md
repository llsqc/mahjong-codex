# TASK-097 性能与回归验收

状态 ASSIGNED
优先级 P0
模块 control
依赖 TASK-096 TASK-206 TASK-209 TASK-217
工作树 cs-perf

## 目标
C# + Python。同机同数据对照主线与 Release，分开记录本地计算、全链模拟、内存和冷启动。

## 依据
benchmarks/、docs/07-performance.md。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
migration/bench/、tests/TASK-097/、reports/TASK-097/、正式任务卡和 progress/handoffs/TASK-097.md。规划工作树 cs-perf。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
输出样本量、P50/P95、失败率、差异明细及未测项，禁止用模拟推断云端速度。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 暂停记录
原 cs-perf 位于 ff01447，未启动开发，无改动。等待 206 及演示 209 验收后才可重新派单，保留原树及分支历史，由子总控同步新基线。纳入 V3.1 离线回归。

206 和 209 已验收。原工作树仅快进至本次分配，保留历史。复验 V3.1 和双来源仅用合成数据，无窗口。

保留 cs-perf 旧版离线测量，UI 还原优先，217 通过后才能重新验收。

## 217 后恢复
总控授权迁移子总控亲自执行和复验。基线 625fb10，复用原 dev/task-097 和 cs-perf，以合并保留 fca97b8 和原始报告。无窗口比较 Python 与 Release，另测正式主页 DemoController 与 Preview，区分旧 DemoPlayer。覆盖同巡切场、回放、旧建议撤销与 20 场 140 局 1498 窗口。仅合成、只读离线包源，不启动 098。
