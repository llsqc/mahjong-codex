# 第32批 · 分析正文排版与本地交付

运行主仓 scratch/Batch32-Layout-1/MahjongCodex.exe，保留整个目录。也可将同名 ZIP 解压到新位置。关闭新版后可直接运行 scratch/Batch31-Readability-2/MahjongCodex.exe 回退。两版记录与收藏各自保留，不迁移数据，勿使用指向早期 RC3 的 Rollback.ps1。

## 同条件改前与改后

| 场景 | 第31批 | 第32批 |
|---|---|---|
| 已有建议 | 页首和卡片均为“本巡建议” | 页首“本巡概览”，卡片“本巡建议” |
| 试打与返回 | 页首仍写“本巡建议” | 页首保留概览，卡片先显示“候选分析”，返回后恢复“本巡建议” |
| 1120×760 外窗，175% | 数字 10 在第一行，“张。”在下一行 | “多10张。”一起移到第二行，五个字符相对正文顶端均约 18.6 DIP |

原句为“两种打法都是五向听。手切东的进张上限比摸切五万多10张。”正式外窗内容区为 1936×1266 像素。另把内容区设成 1120 DIP 时，整句两版都在一行。回归需要保留外窗条件。原文、字号和术语链接保留。排版有调整上限，极窄容器或超长数值仍有自然折行的可能。

## 交付依据

TASK-414 开发提交 ad530136098f3f532ce0787957c0e4b5663fe72f。从该提交隔离导出，用本地 .NET 10.0.405、离线源和已核验的 20 份演示数据运行 migration/package/Build.ps1 -Task228 -Unified -Name Batch32-Layout-1，零警告、零错误。ZIP SHA256 为 `A5DA9ADD40A9ADBC7BEBA3EE18D6B35257FB28B09BB295364297778BCC44CCE8`。

总控核对 15 个项目 DLL，运行 CheckJoint.dll 的 --layout、--midpoint、--library、--library-window、--window。合成排版探针五段正文各 75 档，1,350 组数字单位均未拆开或越界。键盘查词、焦点返回、试打还原、双巡、词库和复盘往返通过。另在空目录解压，清空子进程 DOTNET_ROOT 与 DOTNET_ROOT_X64，主窗口使用包内 10.0.16 运行时正常响应并以 0 退出。

总控截图位于本树 scratch/layout-ad53013609/scratch/joint-76ed37e9907f483e9e4ba87acd7d669c/outer1120.png 和 scratch/layout-ad53013609/scratch/joint-ffcd60133b8042d8802ae504557abde4/compact.png。前者滚动到分歧区，用于核对行位置。另见[开发记录](../reports/TASK-414/layout.md)和[features 复核](../management/reviews/features/TASK-414/ad530136098f3f532ce0787957c0e4b5663fe72f.md)、[desktop 复核](../management/reviews/desktop/TASK-414/ad530136098f3f532ce0787957c0e4b5663fe72f.md)、[visual 复核](../management/reviews/visual/TASK-414/ad530136098f3f532ce0787957c0e4b5663fe72f.md)、[qa 复核](../management/reviews/qa/TASK-414/ad530136098f3f532ce0787957c0e4b5663fe72f.md)。

四条路线对同一开发 SHA 和压缩包均签署 PASS。桌面线五次查词通过。视觉线对照 V3.1 3980c50 和上版，1440×900、1120×760、760×720 三种内容区尺寸各测 120 与 168 DPI，三页共 18 组，另测原失败外窗。125% 为独立进程的 WPF 根布局，未修改系统缩放，未覆盖该比例的系统原生边框。质量线复核 49 词、20 项知识库位置检查和 11 项异常场景。新旧版本各 523 项清单校验通过。使用合成数据与模拟服务，未实发、未读真实日志、未启动游戏、未全测或外发。
