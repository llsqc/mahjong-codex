# TASK-119 合成牌谱导入导出与去重

状态 REVIEW
优先级 P1
模块 replay
依赖 TASK-080 TASK-102 TASK-106
工作树 recordio

## 归属与技术选型
第二十批 control，integration/control 负责验收。规划 recordio。Windows x64、Python 3.13 标准库，合成测试与对照工具。121 可用独立 C# .NET 10 验收桥。生产实现继续由迁移线负责。先读 docs/18-demo-records.md 及对应已验收依赖。

## 目标
实现 record_io.py 的 fingerprint(record) 返回忽略 match_id、title、theme 和 annotations 的内容指纹。提供严格白名单导入导出、去重、路径隔离和隐私拒收，仅临时目录虚构数据。覆盖未知字段、身份信息、隐藏手牌、路径逃逸、重复键、编码、超大输入。禁止打开真实日志或扫描用户目录。

## 写入范围
仅 tests/TASK-119/、reports/TASK-119/、本卡、progress/handoffs/TASK-119.md。scratch 仅本树临时使用。禁止改共享接口、src、dotnet、migration 或其他工作树。仅合成与模拟。禁止实机、抓窗、真实日志、凭据、账号额度、推理、网络服务、全局测试、推送与发布。

## 验收
python -B -m unittest discover -s tests/TASK-119 -v 全部通过且无跳过。记录正反例、复现命令、来源、限制和接入方法。报告及交接不得包含私人数据。

## 进度
ACTIVE 提交 fb0de20。完成合成导入导出、指纹和去重，单卡 13 项通过，无跳过。044 双赛制共 20 场临时样本往返通过。正式 117 库及 090 实际回放留待 121 集成。见 [报告](../reports/TASK-119/README.md) 和 [交接](../progress/handoffs/TASK-119.md)。
