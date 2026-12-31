# TASK-103 网页长时回放与异常恢复压测

状态 ASSIGNED
优先级 P0
模块 control
依赖 TASK-048 TASK-049 TASK-054 TASK-073 TASK-074 TASK-075 TASK-076 TASK-077
工作树 websoak

## 目标
用临时合成 JSONL 和模拟客户端对已合并的五模块做连续回放，统计积压、延迟分布和重复展示。 参考 [模块规格](../modules/control.md) 和 [网页接口](../docs/12-web-contract.md)。

## 写入范围
benchmarks/web_stability/、tests/TASK-103/、reports/TASK-103/、本卡、progress/handoffs/TASK-103.md。公共接口改动由总控协调。

## 验收
验证缺行、错序、断线、重放、时钟回退和文件轮换。区分读入与决策耗时，检查线程、句柄回收，旧建议展示为零。 仅合成数据和模拟服务，记录复现命令及限制。禁止读取实机日志、操作游戏、抓窗、真实推理和账号额度查询。

## 进度
第十六批。只新增本卡子目录及配套测试、报告、交接，不修改已有 Python 基线文件、父包、共享契约或 C# 迁移内容。可独立离线验收，不代替 070、078 或 Steam 实测。
