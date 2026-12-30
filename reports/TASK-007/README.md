# TASK-007 领域校验报告

Windows 11 10.0.26100，Python 3.13.3，仅标准库。基线 e8ae021。输入为未改动的 contracts/example.json、合成快照、动作签名和故障数据。已对照 TASK-003、TASK-004 报告与探针源码。工作目录为 .worktrees/domain。

| 复现命令 | 预期与实际 |
| --- | --- |
| python -m unittest discover -s tests/TASK-007 -v | 18/18 通过。旧请求与探针八字段完全相同，回答通过两侧校验。赤五与普通五合计第五张、错误牌数、错误摸切及错误来牌均拒绝。多吃法、杠、被鸣记录、未知值和事件往返符合预期。拒绝重复或断序事件、对手暗摸、坏输入、过期编号、签名歧义、部分集冒充完整集。 |
| python -m unittest discover -s tests/TASK-003 -v | 4/4 通过，离线模拟子进程。 |
| python -m unittest discover -s tests/management -v | 4/4 通过，原样例与管理检查兼容。 |
| python scripts/manage.py check | OK 41 tasks 4 done |
| git diff --check | 通过，无空白错误。Git 提示检入时按仓库属性转换为 LF。 |

本卡验收为本地领域代码与合成数据测试，无需真实客户端。未实发 Codex、运行 Rust 模型或实战验证。签名测试只核对 TASK-004 的字段约定。完整性测试以独立构造的动作列表验证集合比对逻辑，未实现规则枚举。详见 [类型与边界](../../contracts/domain-v1.md)。后续由 TASK-014、018、021 分别验证事件恢复、合法集来源和真实参考映射。
