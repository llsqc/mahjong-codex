# TASK-113 Windows 便携发布准备

状态 REVIEW
优先级 P1
模块 release
依赖 TASK-051 TASK-069 TASK-079 TASK-085
工作树 portableplan

## 归属与技术选型
第十八批 control · integration/control 验收。规划 portableplan。离线设计和测试工具，Windows x64，Python 3.13 标准库负责验证，静态设计样机可用原生 HTML/CSS/JS。无生产代码或新增依赖。依赖仅取已验收快照。

## 目标
为 098 提供候选目录、运行依赖和第三方许可待核清单、配置升级与回退演练脚本设计。对合成文件清单做允许与禁止项测试，覆盖隐私、模型和依赖缺失。不组包、不发布、不提供法律结论。

## 写入范围
只写 tests/TASK-113/、reports/TASK-113/、本卡和 progress/handoffs/TASK-113.md。禁止改项目根、共享配置、原型目录 prototypes、dotnet、migration、src、其他卡。只用合成输入，不读取真实日志、启动游戏、抓窗、联网、访问账号额度、调用模型或真实 Codex 联合推理。禁止全局测试、推送、合并和发布。

## 验收
报告入口 reports/TASK-113/README.md。给出边界、复现、限制与后续交接。至少一组可重复正反例校验，python -B -m unittest discover -s tests/TASK-113 -v 无失败无跳过。仅提交普通文本、小型合成数据和设计稿。

## 进度
已完成候选目录、许可待核表和配置升级回退演练设计。[报告](../reports/TASK-113/README.md)与[交接](../progress/handoffs/TASK-113.md)已提交评审。仅离线模拟，8 项通过，无跳过。未组包或验证真实环境。
