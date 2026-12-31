# TASK-078 网页协同五模块整链路验收

状态 ASSIGNED
优先级 P0
模块 akagi
依赖 TASK-073 TASK-074 TASK-075 TASK-076 TASK-077
工作树 webcheck

## 目标
连接五个实体模块复跑离线链路，随后按用户就绪情况单独验收 Akagi 网页练习桌。 先读 [公共接口](../docs/12-web-contract.md) 与 [版本调研](../docs/11-akagi-web.md)。

## 写入范围
src/web/integration/、tests/TASK-078/、reports/TASK-078/、本卡和 progress/handoffs/TASK-078.md。其他变更交总控。

## 验收
合成乱序和轮换、双赛制、重复与旧建议零展示，实机单独测文件可见延迟、漏读和建议关联。实机前通知用户打开 Akagi，未获确认不读实际会话。 仅限本卡测试，记录复现命令、环境与限制。禁止真实 Codex、账号与额度查询。

## 进度
五路已合并。先用合成日志进行实体模块离线联调，覆盖普通舍牌和不确定窗口停用。提供只读实机入口与操作说明，实机与离线证据分开。用户未确认就绪前不读取真实日志。
