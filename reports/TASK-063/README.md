# TASK-063 本机 Akagi 离线逐巡练习

Windows x64，Python 3.13.3（只读 env），基线 212af43。Python 入口无新增依赖。真实调用主树已有的 [021 CPU worker](../TASK-021/README.md)，未重建或复制二进制与权重。所有输入均为合成数据。

## 在 localai 工作树复现

~~~powershell
$py = '..\env\.venv\Scripts\python.exe'
$worker = '..\..\scratch\target\debug\akagi-worker.exe'
& $py -B -m src.manual --turn-demo east_only
& $py -B -m src.manual --turn-template hanchan
foreach ($fmt in 'east_only','hanchan') {
    & $py -B -m src.manual --turn-demo $fmt --akagi-worker $worker
}
& $py -B -m src.manual --turn-file tests/TASK-063/example.json --akagi-worker $worker
& $py -B -m src.manual --turn-demo east_only --akagi-worker $worker --timeout-ms 1
$env:PYTHONDONTWRITEBYTECODE='1'
foreach ($task in '063','050','057') {
    & $py -B -m unittest discover -s "tests/TASK-$task" -v
}
& $py -B scripts/manage.py check
git diff --check
git diff --cached --check
~~~

仅显式传入可信的本地 akagi-worker.exe 才启用参考，文件名检查不证明来源。默认预算 5000 ms，支持 1–60000 ms。每次独立启动，随命令结束，无缓存。编号 practice/1/末行序号 仅标识本次单局检查点。原 --load 和 --hand 仍只做快照练习，不支持附加 worker。

## 本人视角格式

以 [半庄合成记录](../../tests/TASK-063/example.json) 或 --turn-template 输出为模板。UTF-8 JSON 最大 64 KiB。只接受 turn-v1 指定字段，不接受执行路径、动作候选或答案。

- match_format 为 east_only 或 hanchan，seat 是本人固定座位 0–3。rows 从 seq 0 的 start_kyoku 开始。bakaze、kyoku、oya、honba、kyotaku、scores、dora_marker 分别为场风、局次、庄家、本场、供托、四家点数、宝牌指示牌。tehais 按座位列四组 13 张，对手每张填问号。
- 从庄家开始按座位循环，seq 严格逐一递增。tsumo 是摸牌，只有本人填明牌，对手填问号。dahai 是公开舍牌，tsumogiri 布尔值标明摸切。使用 MJAI 牌码，赤五为 5mr/5pr/5sr，东南西北白发中为 E/S/W/N/P/F/C。止于本人当前摸牌，不附后续行动。
- buttons 填当前已确认的特殊动作种类，如 ["riichi"]，无则 []。支持 riichi、ankan、tsumo、pass，由 018 核对。仅接受此前全员无鸣牌、无杠、无立直的摸舍序列。无法确认完整历史时请用普通快照练习。不能识别人工删掉整巡后重新编号的记录，也无法核实对手暗手。
- 008 校验并投影事件，逐条维护手牌、牌河、余牌并核对本人摸切身份。018 独立枚举并结合 019 核验自摸，动作不完整或输入错误时返回 2，不调用 worker。021 按决策编号和合法签名映射首选。缺失、超时或首选非法时保留本地结果并显示原因，返回 0。普通舍牌沿用 050 的向听和进张排序，有自摸时停止舍牌比较。

## 结果

真实 CPU 预期双赛制及导入均能返回合法首选。各次 practice/1/9，校验约 6 ms，13 个合法动作，本地手切 1m（1 向听，未见上限 15 张），Akagi 摸切 9m。

| 输入 | CPU 调用含启动与回收 | 结果 |
|---|---:|---|
| 东风战东一 | 64 ms | 通过 |
| 半庄战南一 | 63 ms | 通过 |
| 半庄 JSON 导入 | 58 ms | 通过 |
| 东风战预算 1 ms | 33 ms | timeout，按预期回退 |

时限用于拒绝过期参考，进程创建和清理会增加实际耗时。以上为单次观测。021 未向上游传赛制长度，双赛制只验证输入与调用链。

单元与回归 063 8/8、050 9/9、057 8/8。验证默认零启动、缺失路径、缺项、乱序、错误摸切、对手明牌泄露、快照隔离、非庄家、赤五、和牌及动作冲突。模拟 021 交换层注入合法回复、错号、非法首选和超时，只有合法回复展示参考。未做真实非法模型输出诱发、实战、视觉、捕获、云端、额度请求或打包。总控合并后重打包，包内排除 worker、权重与机器路径。

## 总控 EXE 集成验收

重建后 051 包检查首次因新增 src.rules 未列入允许清单而失败。核对终局调度依赖后仅允许 src.rules 和 src.rules.match，增加中文目录逐巡模板导出及未启用 worker 时的导入测试，051 共 9 项通过。

[62 个文件的 SHA-256](integrated.sha256)。本机解压 B11 目录包并显式传入独立的 021 CPU worker，合成东风、半庄各一次，均建议摸切 9m，参考阶段分别 59 和 62 ms。1 ms 超时测试回退牌效，普通样例、自检与逐巡导入通过。程序与权重未捆绑，未测净机或真实对局。压缩包 SHA-256 为 5c49b05fe59281ceced301d8bf61ea08d1dbbd09f4fd1a914090853fe7645e86。
