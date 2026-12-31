# TASK-110 桌面 UI 与交互设计

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-094 TASK-101 TASK-109
工作树 deskux

## 归属与技术选型
第十八批 control · integration/control 验收。规划 deskux。离线设计和测试工具，Windows x64，Python 3.13 标准库负责验证，静态设计样机可用原生 HTML/CSS/JS。无生产代码或新增依赖。依赖仅取已验收快照。

## 目标
优先交付桌面交互设计，主界面由总控独立实现。为对局助手、逐巡复盘、偏好设置设计状态流、组件尺寸、键盘焦点、窄窗与可访问性，映射 094 现有字段和 096 待接线项。另在报告目录实现可直接打开的 settings.html 单文件设置交互样机，中文、暖白与墨绿、模拟数据、纯原生 HTML/CSS/JS，支持编辑、取消、验证与恢复默认。

## 写入范围
只写 tests/TASK-110/、reports/TASK-110/、本卡和 progress/handoffs/TASK-110.md。禁止改项目根、共享配置、原型目录 prototypes、dotnet、migration、src、其他卡。只用合成输入，不读取真实日志、启动游戏、抓窗、联网、访问账号额度、调用模型或真实 Codex 联合推理。禁止全局测试、推送、合并和发布。

## 验收
报告入口 reports/TASK-110/README.md。给出边界、复现、限制与后续交接。至少一组可重复正反例校验，python -B -m unittest discover -s tests/TASK-110 -v 无失败无跳过。仅提交普通文本、小型合成数据和设计稿。

## 开发进度
已交付[设计报告](../reports/TASK-110/README.md)与单文件设置样机。Python 3 项通过，无跳过。附加原生 JS 模拟控件检查通过，仅离线。详见[交接](../progress/handoffs/TASK-110.md)。
