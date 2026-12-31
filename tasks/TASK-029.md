# TASK-029 便携包与依赖声明

状态 TODO
优先级 P0
模块 release
依赖 TASK-028 TASK-050 TASK-051 TASK-057 TASK-063
工作树 -

## 目标
构建 Windows x64 目录包，检查依赖及许可。重建 057 体验包并验证命令行兼容和手动存档。验证 063 可选本地参考入口及未配置时的降级，不捆绑模型。先读 [模块设计](../modules/release.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
packaging/ scripts/package/ 及 tests/TASK-029/、reports/TASK-029/、本卡和 progress/handoffs/TASK-029.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
不含账号、样本、个人路径、日志，断网启动与缺组件提示。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
