# TASK-601 合成牌桌像素分析与拒识

状态 DONE
优先级 P0
模块 vision
依赖 -
工作树 vision601

## 归属与委托

第23批第二阶段 integration-game 子总控在 integration/integration-game 独立复验，无跨线前置，无 UI 变更。遵守 management/orders/TASK-601.json 和 docs/batch23b.md。

## 技术选型

生产与测试均 C# / net10.0-windows（沿用已有 Vision 工程目标，不改共享配置），dotnet/src/Vision、dotnet/tests/Vision.Tests，复用 Domain.Validation 与已有视觉基线，禁止新增依赖或改共享契约。

## 目标

实现 public MahjongCodex.Vision.TableAnalyser : IAnalyser，无参构造，public static Pixels Fixture(int step)。0 等待，1..59 对局含摸打变化，60 完赛。通过实际 BGR 像素分析有效区域、黑边、牌桌与结算，分区检测手牌、摸牌、牌河、副露、宝牌和局况，模板匹配与拒识。未校准返回未知，不得用步号、隐藏标记或固定结果旁路分析。遵守 docs/10-steam-calibration.md 区域名、坐标与批次值域，原图不得外传。

## 写入范围

仅 dotnet/src/Vision/Validation/、dotnet/tests/Vision.Tests/Validation/、本卡、progress/handoffs/TASK-601.md、reports/TASK-601/、tests/TASK-601/，临时文件本树 scratch。只用合成像素。禁止进程窗口探测、游戏与真实输入、真实推理、网络、真实日志、账号额度、070 账本、CAPTURE_READY、跨树修改、推送发布。契约冲突停报。

## 验收

本机锁定离线还原，dotnet test dotnet/tests/Vision.Tests --no-restore --filter FullyQualifiedName~Validation。覆盖 61 步、摸打变化、分区合法、黑边或缩放、遮挡或破坏、异常输入和取消。交接记录命令、实际结果、未知与后续实测依赖，不宣称实机精度。管理检查与 git diff --check。

## 进度

合成像素识别与拒识完成，16 项定向测试全部通过。详见 reports/TASK-601/README.md，已通过 audit、[路线独立复验](../management/reviews/integration-game/TASK-601/40b1a51995a2acc0e5ade2c4090dd1a118514087.md)及 accept。合并候选 dotnet test dotnet/tests/Vision.Tests --no-restore -p:TargetPlatformDisplayName=Windows 共 46 通过，零失败零跳过。未做实机与跨线联测。
