# TASK-113 交接

- REVIEW，dev/task-113，portableplan，基线 d99fce2，ACTIVE 3073f54。
- 为 098 设计 win-x64 自包含目录、依赖与许可核对、包外双配置切换回退。未变更生产接口。活动记录及配置字段仅为建议。
- 仅本卡、此交接、reports/TASK-113/README.md 和 tests/TASK-113/test_portable.py，无其他待交文件。
- Windows x64，Python 3.13.3 标准库。在 portableplan 首先执行 git status -sb，再执行 python -B -m unittest discover -s tests/TASK-113 -v。合成测试 8/8，无跳过。详见[报告](../../reports/TASK-113/README.md)。
- 本卡无阻塞。无真实运行、文件扫描或组包。许可、完整依赖与磁盘恢复待 098 正式获派且前置完成后核验，实机及发布另需放行。
- 请 integration/control 独立复验本卡后按流程验收。勿将示例清单用作正式放行依据。

## 离线验收

23981fec3754d392b86276bdb400759ba5875883 通过 TASK-113、TASK-046、TASK-052、TASK-055、TASK-064、TASK-079、management。未执行实机或真实推理。
