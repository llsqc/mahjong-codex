# TASK-102 Akagi 会话发现与只读连接

状态 REVIEW
优先级 P0
模块 akagi
依赖 TASK-052 TASK-073 TASK-076
工作树 webselect

## 目标
根据用户配置路径在合成目录发现普通会话候选，提供显式选择、连接和断线提示，交给 Tail 读取。 参考 [模块规格](../modules/akagi.md) 和 [网页接口](../docs/12-web-contract.md)。

## 写入范围
src/web/discovery/、tests/TASK-102/、reports/TASK-102/、本卡、progress/handoffs/TASK-102.md。公共接口改动由总控协调。

## 验收
多候选不擅自连接。拒绝越界、链接、敏感目录和未知文件，验证文件替换与跨局隔离，不自动启动程序。 仅合成数据和模拟服务，记录复现命令及限制。禁止读取实机日志、操作游戏、抓窗、真实推理和账号额度查询。

## 进度
第十六批。只新增本卡子目录及配套测试、报告、交接，不修改已有 Python 基线文件、父包、共享契约或 C# 迁移内容。可独立离线验收，不代替 070、078 或 Steam 实测。

已完成显式会话选择与只读 Tail 接入。替换、截断、失读后撤销旧流并要求重新选择。15 项离线测试通过，见[报告](../reports/TASK-102/README.md)和[交接](../progress/handoffs/TASK-102.md)。网页 logs 根由调用方单独传入，配置接线待总控协调。未进行实机验证。
