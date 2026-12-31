# TASK-217 交接

- 开发交接时为 REVIEW，dev/task-217，工作树 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-render，起点 750c7a8，提交取 git log -1 --format=%H dev/task-217。
- 默认进入正式助手，切场、复盘、偏好、独立浮窗、三种鸣牌练习均为合成演示。只改本卡 App、Desktop 视图和展示模型、Task217 测试、打包说明和卡内记录。
- [复验报告](../../reports/TASK-217/README.md) 含命令、原型、窗口图、限制与整包 SHA256。42+4+1 项定向通过。程序在本树 scratch/MahjongCodex-V31-win-x64-217rc3/MahjongCodex.App.exe，同名目录旁 ZIP，图在 scratch/screens/rc3-*.png。
- 原始交接的验收限制与结论更新见下。旧包不变。

## 迁移线验收 DONE

- 审核提交 e95f107e81930d8a71a14bacc82ec79ffa774872。迁移树无快进合并后，dotnet 和 migration/demo 与审核提交一致。Release 离线复验 Desktop 210–215 共 42/42，App 209、216、217 共 5/5。
- 项目总控从独立目录 D:/tools/MahjongCopilot/MahjongCodex/scratch/V31-217rc3/MahjongCodex-V31-win-x64-217rc3 启动，39 个文件与 RC3 清单相符。确认主页、复盘、设置、独立浮窗及小屏对照，接受回放条与内容差异。V 切为紧凑、复盘选择第二巡同步浮窗、Esc 隐藏、返回对局保持第二巡均通过。
- 视觉结论限定本机 150%。100% 和 125% 未实测。仅关闭 cs-render/scratch 下本轮三个试验实例，保留独立交付程序。097 和发布继续暂停，无新增派单。
