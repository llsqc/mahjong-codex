# TASK-112 Akagi 安装兼容性检查规范

状态 REVIEW
优先级 P0
模块 akagi
依赖 TASK-085 TASK-102 TASK-109
工作树 akagispec

## 归属与技术选型
第十八批 control · integration/control 验收。规划 akagispec。离线设计和测试工具，Windows x64，Python 3.13 标准库负责验证，静态设计样机可用原生 HTML/CSS/JS。无生产代码或新增依赖。依赖仅取已验收快照。

## 目标
基于 109 补充网页日志、worker、权重分离的兼容矩阵，输入只允许虚构元数据。覆盖路径、权限、协议版本、文件轮换、权重缺失和安全恢复，提供离线矩阵校验及对 096 的接入建议，不扫描本机。

## 写入范围
只写 tests/TASK-112/、reports/TASK-112/、本卡和 progress/handoffs/TASK-112.md。禁止改项目根、共享配置、原型目录 prototypes、dotnet、migration、src、其他卡。只用合成输入，不读取真实日志、启动游戏、抓窗、联网、访问账号额度、调用模型或真实 Codex 联合推理。禁止全局测试、推送、合并和发布。

## 验收
报告入口 reports/TASK-112/README.md。给出边界、复现、限制与后续交接。至少一组可重复正反例校验，python -B -m unittest discover -s tests/TASK-112 -v 无失败无跳过。仅提交普通文本、小型合成数据和设计稿。

## 进度
已完成 32 条合成场景、2520 种组合检查和 096 接入建议。7 项测试通过，未做真实安装验证。见[报告](../reports/TASK-112/README.md)和[交接](../progress/handoffs/TASK-112.md)。
