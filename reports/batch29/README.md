# 第29批 · 正式主程序整合

一级总控直接整合，未派单。候选目录为主仓 scratch/Batch29-71307078。打开 MahjongCodex.exe，保留整个目录。根目录无其他 exe。engine/akagi-worker.exe 仅供内部启动，runtime 内的 createdump 属于 .NET。保留旧版和完整 Akagi，不自动搬迁配置或历史。

对局助手内切换网页练习。逐巡复盘内有练习记录、合成对局存档及未完成与重建。偏好设置内可指定备用 Akagi。复用原练习控件和存档校验，切离演示后暂停计时、隐藏演示悬浮窗。独立网页入口仍不写复盘，原日志路径支持练习记录。首次进入不连接，用户选赛制并确认开桌后才启动独立链路。

## 离线构建与验收

在 control 按第28批准备本地引擎及离线源。环境变量 MahjongAkagiCoreHash 设置为已验证 worker 的 SHA256，运行 migration/package/Build.ps1 -Task228 -Unified 并提供新的 Name、Feed 与 DotNetHome。ZIP 只含应用和运行时。构建脚本在 ZIP 生成后为本机目录放置引擎及许可。核对 ZIP、524 个包内文件、根目录入口和本机模型摘要，复制到新目录并逐文件复核。

- MahjongCodex.exe SHA256 为 BE6E90DB616194CB3AD981CBA7A745D5437FE0A653CE618021525F4F2B09F86D
- worker SHA256 为 F3684999F8214ED6DF880FD3A7811E26B6D9681B7CEAF4B60FB170873DBF20BD
- tests/Unified、Direct、Joint 均以 CandidateDir 指向候选包构建。合成东风与半庄筛选、巡次和分歧、导出防覆盖、导入及损坏拒绝通过。离线 Chromium 合成网页、本机 CPU、模拟 Codex 及清除通过，另测吃、杠、立直、缺口拒绝、取消和 WPF 模拟建议撤销。没有真实推理、游戏接入或账号检查。
- dotnet test Release 定向回归 Desktop 156/156，Replay 82/82，App 117/119。修复旧设置枚举 AkagiDirect 引起的越界。TASK-219 的 LinksRejected 和 AfterVerifyDisconnectOnce 的 link 用例因 Windows 无创建符号链接特权未能完成，未跳过或放宽校验。

## 窗口检查

原型 3980c50 的 prototypes/desktop/index.html 离线渲染。175% 下按 1440×900 与 1120×760 逻辑尺寸检查，实际像素 2520×1575 与 1960×1330。原型见本地 scratch/ref29-f49264/dpi0 至 dpi3，最终包隔离副本见 scratch/ui29-3131bb78。隐藏系统 .NET 路径后核对模块来自包内。初版选中练习仍显示演示，修正模板触发器后重新打包复查。

逐页核对三页及各子页、返回首页，较小尺寸复查首页。导航、牌面、金色高亮及建议和风险双栏保留。与原型相比，页内切换条和回放控件占用纵向空间，复盘展示展开的合成详情，练习保留原深色牌桌。未全面复验 125%、更窄窗口、独立悬浮窗全部状态，未作整体验收关闭。真实网页动作、引擎与真实 Codex 联动等用户确认后再测。
