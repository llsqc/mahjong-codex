# TASK-117 交接

- REVIEW，dev/task-117，showcase，派单基线 c164f2c，ACTIVE 474251a。
- 已交 20 场完整精选 v1 及确定性构造、正反例，位于 tests/TASK-117/。reports/TASK-117/README.md 附逐场回放统计、逐局计分表和 120 的事件定位。另改本卡和本交接。无共享接口请求，无待提交交付文件。scratch 临时 C# 验证未纳入提交。
- Windows x64、Python 3.13.3。进入指定工作树先运行 git status -sb，再运行 python -B -m unittest discover -s tests/TASK-117 -v，6 项通过，无跳过。重建命令 python -B tests/TASK-117/showcase117.py。按 8c8abb0 只读源码在 scratch 使用 SDK 10.0.405 离线实跑 Simulation，20 场 140 局 13826 事件 1498 个完整决策窗口，另验证 19/20 断序和非法摸牌拒绝。
- 仅合成自摸，未覆盖荣和、杠、流局、延长赛或在线恢复。无实机、真实日志、模型、账号额度、联网、全局测试、推送发布。117 注释留空，120 旁路补演示注释，恢复测试为副本失效后重读完整流。
- 无阻塞。总控请复验本卡范围并合并，121 按冻结契约独立门禁。特别核对 13/14 庄和后连庄、11/12 供托已包含在 hora.deltas。

## 离线验收

f007c450656981b7592a030dd032c7c18f729439 通过 TASK-117、TASK-046、TASK-052、TASK-055、TASK-064、TASK-068、TASK-075、TASK-076、TASK-100、TASK-103、TASK-105、TASK-106、TASK-107、management。未执行实机或真实推理。
