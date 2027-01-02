# TASK-504 交接

- REVIEW，desktop504，dev/task-504，基线 162e782，实现与探针 10be000847608874c1f6128738564a3dba0571ae。仅本卡 M1 D1–D3。Theme/KnowledgeView、Comparison、tests/TASK-504、本卡和报告。未改共享契约与依赖。
- 见 reports/TASK-504/README.md 运行命令、逐项文案和证据。Release 零警告错误，无窗 81 项、带窗 95 项通过。实际175%与125%内容布局区分。缺手摸切标记仅测展示函数，领域拒绝该输入。正式宿主联调、真实读屏与独立视觉仍待复核。
- 本树 scratch/home、scratch/packages 为隔离 SDK 目录，scratch/compare、scratch/m1-baseline.txt 留基线，scratch/m1 留探针与截图，dotnet/src/{Desktop,Domain,Strategy,Tiles}/{bin,obj} 为构建缓存，以上共约 7.6 MiB。保留证据，无清理。第32批与回退包未触及，双版本盘点归上级。
- 待 desktop 二级复验和一级协调 visual、qa 审核。未访问真实数据或服务，无推送、合并或后段授权。

## desktop 二级 M1 复验

开发 967b22c4dce9e69213d2eb66aaa1a7d092e11180，audit 12 路径。desktop/scratch/m1review 由该 SHA git archive 取 Desktop、Domain、Strategy、Tiles、TurnEvidence 与 tests/TASK-504；按开发报告离线 Release 重建，无窗 81/81，合成窗 95/95（含 81）。见 off.txt、window.txt 和 scratch/m1/*.png。独立 tests/Probe/Compare.csproj 复用 503 合成样本，锁定还原、Release 后 dotnet scratch/compare/bin/Release/net10.0-windows/Compare.dll，probe3.txt 21/21。初测误把风险表 86 张计入试打正文、把内联金额当单个 TextBlock，按 7.1 分区并核对内联金额和完整自动化名称后复测。试打正文 76，表保留首选 86。D1 反射创建指定强类型委托，14 张含赤五及支付表反复切换 780、330、235、420、820 DIP，未见横向越界。group780.png 和 group235.png 已人工核对。以上仅控件，未覆盖实际屏幕阅读器、物理输入、正式联合包与全页视觉；第26项受领域约束仅直接测展示函数。待一级协调联合复验，保留 REVIEW，未 accept 或合入。

## 第34批收妥 M1

按 docs/copy-final-scope.md 收妥 967b22c4dce9e69213d2eb66aaa1a7d092e11180。M1-2 desktop、visual、qa 全部 PASS，保留两版记录，audit、accept 通过。交接同名新增冲突保留完整开发原文和本线追加段。合并候选 dotnet、tests 与开发提交一致，按 reports/TASK-504/README.md 离线 Release 复跑，零警告错误，无窗 81/81、互斥窗口 95/95（含前者）。日志 scratch/merge504-off.txt、scratch/merge504-window.txt。本卡 DONE。实际读屏软件与物理输入未测。终版文案另卡。
