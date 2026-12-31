# TASK-501 独立中文验证中心与合成宿主

状态 REVIEW
优先级 P0
模块 ui
依赖 -
工作树 desktop501

## 归属与委托

desktop 子总控 integration/desktop 负责验收。委托 management/orders/TASK-501.json。visual 独立复核开发 SHA，未过停 REVIEW。依据 docs/batch23b.md，仅使用 d3f2227 中已有的 Domain/ValidationContracts.cs，跨线装配归一级。

## 技术选型

第23批第二阶段，桌面界面，C# WPF / MVVM net10.0-windows x64，dotnet/src/Desktop/Desktop.csproj。沿用桌面色彩，新增独立验证中心，不改原有 V3.1 首页、导航和 TASK-500。不引入新依赖。

## 目标与范围

实现 public MahjongCodex.Desktop.ValidationWindow(IControl control) : Window。按用户批准的上中下布局，上部连接、多目标选择与自动环境参数，中部状态、统计、延迟和可切换区域的安全 PNG 预览，下部事件异常及控制。清楚区分合成和授权。支持检测、开始、暂停、恢复、停止、紧急停止及关闭释放，后台 Changed 安全调度，处理无源、无图、故障、切换与过期更新。仅消费 IControl，不接收原始像素，不自建采集或存档。
仅写 dotnet/src/Desktop/Validation/、tests/TASK-501/、reports/TASK-501/、本卡与 progress/handoffs/TASK-501.md。临时目录用本树 scratch。禁止改共享工程和契约、跨树写入、创建下级、网络、真实进程与窗口探测、桌面采集、游戏、真实输入、实机、真实日志、账号、额度、真实推理、070 账本、就绪标记、全局测试、推送和发布。

## 验收

仅本项目自建合成窗及假 IControl，提供独立可运行测试宿主和明确操作方式供 visual 审核。点加载 D:/MahjongCodex/scratch/activate.ps1，锁定 D:/MahjongCodex/scratch/feed 离线源 --locked-mode -p:NuGetAudit=false。Release 构建、定向测试上述状态、命令与选中目标、区域预览、后台更新、关闭释放和多尺寸布局。记录命令、结果、哈希、阻塞和未测项。python -B scripts/manage.py check、git diff --check 后提交。

## 进度

已交付验证中心和独立假源宿主，64 项定向检查通过。命令和哈希见 reports/TASK-501/README.md。待 desktop、visual 复验，跨线装配由一级负责。
