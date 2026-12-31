# TASK-111 悬浮窗展示与撤销规范

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-094 TASK-101 TASK-108
工作树 overlayux

## 归属与技术选型
第十八批 control · integration/control 验收。规划 overlayux。离线设计和测试工具，Windows x64，Python 3.13 标准库负责验证，静态设计样机可用原生 HTML/CSS/JS。无生产代码或新增依赖。依赖仅取已验收快照。

## 目标
定义悬浮窗紧凑和展开信息优先级、来源、理由、降级提示、失焦清空、跨巡去重、过期撤销的状态表和合成序列。对照 094 模型和 108 预算，测试关键转换，不重复实现 WPF。

## 写入范围
只写 tests/TASK-111/、reports/TASK-111/、本卡和 progress/handoffs/TASK-111.md。禁止改项目根、共享配置、原型目录 prototypes、dotnet、migration、src、其他卡。只用合成输入，不读取真实日志、启动游戏、抓窗、联网、访问账号额度、调用模型或真实 Codex 联合推理。禁止全局测试、推送、合并和发布。

## 验收
报告入口 reports/TASK-111/README.md。给出边界、复现、限制与后续交接。至少一组可重复正反例校验，python -B -m unittest discover -s tests/TASK-111 -v 无失败无跳过。仅提交普通文本、小型合成数据和设计稿。

## 进度
已完成[展示与撤销规范](../reports/TASK-111/README.md)及[交接](../progress/handoffs/TASK-111.md)。本卡离线合成测试 10 项通过，无失败或跳过。未执行真实窗口或推理验证，待总控复验。
