# TASK-125 交接

- REVIEW，dev/task-125，.worktrees/extracases，基线 e5e7b71，ACTIVE 提交 fb661b1。
- 东风 2 场南入、半庄 2 场西入，各含延长首局及第二局逆转。复用 117 常规局和 116 七对子延长局。每场最高不足三万才延长，首次达标终局。
- 仅 tests/TASK-125/ 下生成器、测试与四份 matches，reports/TASK-125/README.md、本卡及本交接。无共享接口请求，无待提交文件。
- Windows x64，Python 3.13.3，.NET 10。工作树根目录首条复验命令 python -B -m unittest discover -s tests/TASK-125 -v，5 项通过、零跳过。115 逐场校验、119 往返与去重、121 真实离线 C# 090 回放全部通过。四场 5 / 6 / 9 / 10 局，快照 546 / 538 / 852 / 968，逐场无错误。时钟为模拟，数据全合成。
- 已执行 python -B tests/TASK-125/extension125.py 和 python -B tests/TASK-115/schema.py tests/TASK-125/matches。逐局账本、分数、测试边界见 reports/TASK-125/README.md。提交前执行 python scripts/manage.py check 和 git diff --check。
- 无阻塞。未做实机、捕获、真实日志、推理、额度或联网操作。未覆盖流局、同分、连庄及延长整风。由项目总控复验并合并，保持原 20 场与复杂库分离。

## 离线验收

4be8b1ea8bf13cdb95c6242ffef9272046c83448 通过 TASK-125、TASK-046、TASK-052、TASK-055、TASK-064、TASK-068、TASK-075、TASK-076、TASK-080、TASK-100、TASK-102、TASK-103、TASK-104、TASK-105、TASK-106、TASK-107、TASK-114、TASK-115、TASK-119、management。未执行实机或真实推理。
