# TASK-015 赛制与终局状态机

状态 DONE
优先级 P0
模块 state
依赖 TASK-007
工作树 match

## 目标
按房间参数判断连庄、延长、结束及未知。先读 [模块设计](../modules/state.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/rules/match/ 及 tests/TASK-015/、reports/TASK-015/、本卡和 progress/handoffs/TASK-015.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
同一东四局切换赛制，南四局庄家、流局、击飞和同分样例。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第三批，独立工作树 .worktrees/match。对东风战、半庄战使用可配置规则，处理东四局差异、南四局、连庄、流局、延长、击飞、供托和同分顺位。未知规则返回不确定，不硬编码推断。

已完成赛程与局末转移，复用 State。9 项合成测试通过，真实客户端未测。详见 reports/TASK-015/README.md 与 progress/handoffs/TASK-015.md。

总控验收通过。参数化四麻终局规则，未确认规则保持未知。
