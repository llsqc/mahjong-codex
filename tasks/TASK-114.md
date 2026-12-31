# TASK-114 决策质量验收标准

状态 REVIEW
优先级 P1
模块 decision
依赖 TASK-064 TASK-107 TASK-108
工作树 qualitygate

## 归属与技术选型
第十八批 control · integration/control 验收。规划 qualitygate。离线设计和测试工具，Windows x64，Python 3.13 标准库负责验证，静态设计样机可用原生 HTML/CSS/JS。无生产代码或新增依赖。依赖仅取已验收快照。

## 目标
在 107 和 108 之上定义候选上线门槛。区分安全硬约束、分层质量、时延目标和证据不足，提供合成输入与判定测试覆盖通过、拒绝、未知、分母为零，不能将模拟结果判为真实上线通过。

## 写入范围
只写 tests/TASK-114/、reports/TASK-114/、本卡和 progress/handoffs/TASK-114.md。禁止改项目根、共享配置、原型目录 prototypes、dotnet、migration、src、其他卡。只用合成输入，不读取真实日志、启动游戏、抓窗、联网、访问账号额度、调用模型或真实 Codex 联合推理。禁止全局测试、推送、合并和发布。

## 验收
报告入口 reports/TASK-114/README.md。给出边界、复现、限制与后续交接。至少一组可重复正反例校验，python -B -m unittest discover -s tests/TASK-114 -v 无失败无跳过。仅提交普通文本、小型合成数据和设计稿。

## 进度
第十八批 qualitygate，基线 d99fce2。完成安全、分层质量、时延及证据不足的离线判定。13 项合成测试通过，零跳过。真实上线未知，待总控复验[报告](../reports/TASK-114/README.md)与[交接](../progress/handoffs/TASK-114.md)。
