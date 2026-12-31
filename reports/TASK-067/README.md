# TASK-067 离线决策链路验证

2026-12-31，Windows 11 AMD64 10.0.26100，Python 3.13.3，基线 200d4ce。使用主项目已有 021 debug CPU 单次 worker，无外部 Python 依赖。仅使用 063 内置合成摸舍前缀，东四与南四各一局，庄家座位 0，分数 29200、31200、21000、18600，目标争一。对手摸牌遮蔽。Codex 和玩家行为始终模拟。

## 复现

在 pipeline 工作树根目录运行。合并后可将 worker 参数改为主项目本地路径。命令行每行输出一条 JSON，任一场景未达预期返回 1，参数错误返回 2。

~~~powershell
$worker = '..\..\scratch\target\debug\akagi-worker.exe'
python -B -X utf8 -m src.decision.pipeline --akagi-worker $worker
python -B -X utf8 -m src.decision.pipeline --akagi-worker $worker --search
python -B -m unittest discover -s tests/TASK-067 -v
python -B -m unittest discover -s tests/TASK-060
python -B -m unittest discover -s tests/TASK-056
~~~

两遍各 8/8，退出码均为 0。单元测试 067 通过 4 项，含注入、非法与错轮参考、搜索运行中和已关闭、截止与复盘。060 通过 6 项，056 通过 8 项。仅入口显式启动真实 CPU 进程。

## 实测毫秒

以下为默认关闭搜索的一遍。wall_ms 从启动本轮决策到终态轮询返回，不含生成输入、回放、收尾。reference_wall_ms 是真实适配器调用区间，包含进程启动。正常及缺参考使用单调时钟与线程池。超时和取消用队列执行器，虚拟时钟仅由模拟客户端推进，CPU 仍受真实时间上限约束。stages_ms 与复盘 elapsed_ms 按 clock 字段解释，虚拟阶段的 0 不代表真实零开销。

|合成 decision_id|真实 wall_ms|真实 reference_wall_ms|虚拟 ms|模拟请求|预期及实际|
|---|---:|---:|---:|---:|---|
|east_only-normal/1/9|130.69|125.33|—|1|核验修正，改选|
|east_only-missing/1/9|62.79|—|—|0|注入不可用，无建议|
|east_only-timeout/1/9|119.64|56.90|4500|1|晚答丢弃，参考兜底|
|east_only-cancel/1/9|118.99|57.23|125|1|取消后晚答，无展示|
|hanchan-normal/1/9|120.65|116.24|—|1|核验修正，改选|
|hanchan-missing/1/9|62.01|—|—|0|注入不可用，无建议|
|hanchan-timeout/1/9|122.47|59.78|4500|1|晚答丢弃，参考兜底|
|hanchan-cancel/1/9|121.58|59.05|125|1|取消后晚答，无展示|

每轮本地分析、记忆、顺位与风险可用，独立枚举 13 项动作。有效参考每轮一次，模拟请求含 13 项 endgame 事实，编号及快照一致。正常局参考和模拟均选摸切 9m，核验将 offline 修正为“舍牌后向听数为1，改善牌中未见14张（含他家暗手等）。”复盘记录玩家手切赤五万，确认改选。每个独立复盘内部重编号为 m1/h1/d1，跨场景用外层 decision_id 区分。

开启搜索后按相同顺序实测 wall_ms 为 172.40、82.34、131.07、131.74、123.51、61.32、130.58、130.96。逐行比较两遍的编号、请求数、终局事实数、理由、展示、玩家、原因码、修正和晚答均一致，截止均为 4500/5000 ms。搜索限 50 ms 和 2000 探测，仅在决策结束后查询一次并取消，1 次 timeout、6 次 budget、1 次 running，未验证完整搜索质量。资源竞争可影响墙钟耗时。

范围限合成末局摸牌，模拟客户端直接沿用参考并提供待修正理由，不能据此评价策略强弱、真实云端延迟或 Steam 达标率。未做云端、额度、游戏、视觉、捕获或常驻验证。无程序、权重或用户数据随附。
