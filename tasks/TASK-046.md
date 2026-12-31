# TASK-046 复杂副露与振听回放

状态 DONE
优先级 P0
模块 replay
依赖 TASK-008 TASK-018 TASK-019 TASK-032 TASK-044
工作树 melds

## 目标
用合成可见事件构造吃、碰、明杠、暗杠、加杠、抢杠和振听场景，复用实际动作枚举、回放及局面逻辑。 先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/replay/simulation/melds/ 及 tests/TASK-046/、reports/TASK-046/、本卡和 progress/handoffs/TASK-046.md。其他路径修改请求交总控。

## 验收
核对合法与拒绝动作、红五归属、过荣后临时振听解除及立直振听持续。区分真实规则支持与模拟资格，未支持项列出最小复现。 只做离线非视觉验证，记录命令、环境、实际结果及限制。

## 进度
第八批独立工作树 .worktrees/melds，以第七批已验收接口为准。
已完成 11 个合成场景及 9 项离线测试，详见[报告](../reports/TASK-046/README.md)和[交接](../progress/handoffs/TASK-046.md)。抢杠资格标记和过荣选择为模拟输入。

总控离线验收通过。9 项通过，合成副露和振听回放，抢杠时机由场景给定。
