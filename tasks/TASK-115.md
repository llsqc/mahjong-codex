# TASK-115 展示牌谱契约校验与索引

状态 REVIEW
优先级 P0
模块 replay
依赖 TASK-044 TASK-080 TASK-106
工作树 recordschema

## 归属与技术选型
第二十批 control，integration/control 负责验收。规划 recordschema。Windows x64、Python 3.13 标准库，合成测试与对照工具。121 可用独立 C# .NET 10 验收桥。生产实现继续由迁移线负责。先读 docs/18-demo-records.md 及对应已验收依赖。

## 目标
实现 schema.py 的 validate(record) 成功返回 None，失败 ValueError。只读单条记录，严格检查容器、牌编码、事件顺序、可见性、座位、分数转移及批量唯一性。提供目录索引 CLI，输出赛制、局数、事件数与自家决策数。遵守冻结接口，使用044转换及自造小样本做正反例。不要私自增加 117 必填字段。

## 写入范围
仅 tests/TASK-115/、reports/TASK-115/、本卡、progress/handoffs/TASK-115.md。scratch 仅本树临时使用。禁止改共享接口、src、dotnet、migration 或其他工作树。仅合成与模拟。禁止实机、抓窗、真实日志、凭据、账号额度、推理、网络服务、全局测试、推送与发布。

## 验收
python -B -m unittest discover -s tests/TASK-115 -v 全部通过且无跳过。记录正反例、复现命令、来源、限制和接入方法。报告及交接不得包含私人数据。

## 进度
已交付单场校验、严格 JSON 加载和目录索引。离线测试 12 项通过，无跳过。044 转换及自造 20 份索引通过。正式 117 库和 090 实跑待 121 集成复验。见 [报告](../reports/TASK-115/README.md) 与 [交接](../progress/handoffs/TASK-115.md)。
