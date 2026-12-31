# TASK-051 Windows x64 EXE 预打包

状态 DONE
优先级 P0
模块 release
依赖 TASK-006 TASK-042 TASK-047
工作树 portable

## 目标
使用已有 PyInstaller 构建独立目录型控制台 EXE，提供可重复打包脚本和无交互自检。先对已合入本地模块做真实运算自检，预留自动发现 050 和 052。 先读 [模块设计](../modules/release.md) 和 [体验版接口](../contracts/preview-v1.md)。

## 写入范围
packaging/preview/ 及 tests/TASK-051/、reports/TASK-051/、本卡和 progress/handoffs/TASK-051.md。其他路径修改请求交总控。

## 验收
实际构建并在不同工作目录、含中文及空格路径运行 EXE 自检，核对退出码、x64、依赖和敏感文件排除。产物放本树 dist/，不提交二进制。不得以自检替代正式体验版或净机验收。 仅离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第九批独立工作树 .worktrees/portable，不依赖同批未合入的代码。
已完成两次构建与 8 项离线测试，真实 EXE 异目录、中文空格路径、退出码及包检查通过。[报告](../reports/TASK-051/README.md) · [交接](../progress/handoffs/TASK-051.md)。050/052 合入后待总控重建联验，净机另验。

总控离线验收通过。8 项通过，已整合手动输入与配置模块，中文路径解压交互验证通过。未测净机。
