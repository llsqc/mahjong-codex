# TASK-119 合成牌谱导入导出与去重

Windows x64，Python 3.13.3 标准库。基线 c164f2c，开发分支 dev/task-119。仓库根目录执行以下命令。

```powershell
python -B -m unittest discover -s tests/TASK-119 -v
python scripts/manage.py check
git diff --check
```

## 接入

用 importlib.util.spec_from_file_location 按绝对路径加载 tests/TASK-119/record_io.py，或在单卡测试目录中 import record_io。模块加载无文件访问。示例中的 record 由调用方提供，为已确认来源的 v1 虚构对象。

```python
from tempfile import TemporaryDirectory
from pathlib import Path
import record_io as io

with TemporaryDirectory(dir=Path("scratch").resolve()) as root:
    path = io.export_record(root, record)
    restored = io.import_record(root, record["match_id"])
    assert restored == record
    assert io.deduplicate([record, restored]) == [record]
    key = io.fingerprint(restored)
```

示例要求本树 scratch 已存在。只接受调用者指定的独占本地临时目录和 ID，文件名固定为 ID.json。无枚举、无覆盖、无自动删重。输入结构或内容错误抛 ValueError，文件不存在、已存在及权限问题等保留 OSError。内存接口 dumps 返回 UTF-8 bytes，loads 只收 bytes。单文件上限 2 MiB，拒绝 BOM、重复键、浮点和非有限数。导出前先验完再独占创建文件。

121 可直接调用 fingerprint(record)。按 docs/18-demo-records.md 去掉 match_id、title、theme、annotations，保留格式、版本、合成标记、事件原序和终分，递归按键排序，紧凑 UTF-8 JSON 取 SHA-256 小写十六进制。指纹不承担内容校验，供门禁独立比对。deduplicate 按输入顺序逐条执行导出校验，等内容保留首条对象，不合并注释。同 ID 不同内容整批拒绝，包括曾被去重的别名。建议 121 先核对原始场数、ID 和指纹唯一性，避免去重掩盖重复交付。

## 证据与范围

- 13 项单测通过，无跳过。以 044 的 src/replay/simulation/scenarios.py 为来源，补 start_game.id=0，改变首局可见指示牌，按 deltas 推导终分。两赛制各 10 场，分别每场 5 和 9 局，共 140 局。20 场逐对象、逐字节往返一致，双份输入保留 20 场。仅用于检验传输差异和完整边界，沿用场景给分，不证明改变指示牌后的番符，也不计入 117 精选库。
- 验证元数据换皮、键序、数组顺序、ID 冲突、注释、赤五、副露字段、供托扣分和结算衔接。立直插入仅测账面，副露仅测字段。拒绝各层未知字段、暗牌、错误牌码、越界座位、类型混淆、缺局界、错分、身份标记、路径穿越、保留名、UNC、硬链接、模拟重解析点、错文件名、坏编码、重复键、深嵌套及超限。首轮超限读测试遗留的虚构文件干扰空目录断言，已在同一临时目录内移除该夹具后复测通过。
- 参考 080 的确定性导出、102 的隔离与链接检查、106 的座位投影和事件定位。只读 git show 8c8abb0 下 Replay/SyntheticMatch.cs、Simulation.cs、GameState/Tracker.cs、Transitions.cs。保留裸事件和一基序号语义，仅传 events 给 090 的 WebRow 包装器。每局以 scores 核对上局结果，reach_accepted 扣千点，hora 或 ryukyoku 仅累加一次 deltas，终局合计十万。hora 可省略 pai。未识别的扩展字段拒收。
- 本卡做传输和局界检查。完整合法动作、张数、轮庄和注释语义交 115、120、121。未读取 117 正式文件，未执行 .NET，实际 20 场逐事件回放留给 121。无真实日志、账号、捕获、推理、网络、生产修改或全局测试。

## 限制

标题和动作最多 64 字符，注释正文最多 256，要求含汉字，按规范化后的字符和敏感标记过滤。ID 另排除设备名、明显身份标记和连续 11 位数字。可能误拒特殊标点或长数字，不能识别所有自然语言姓名或确认数据来源。仅限已知合成输入。临时目录由调用者创建和清理，不接受不可信根目录、映射网络盘或并发写入环境。逐级检查链接和打开后文件身份不能原子排除换链，写入中断可能留下残片。无生产接入或共享依赖请求。
