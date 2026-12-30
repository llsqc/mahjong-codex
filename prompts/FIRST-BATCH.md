# 第一批启动指南

保留主目录作为总控。本批新开 **3 个 Codex 会话**，各自打开下面对应的文件夹后粘贴提示词。若选择工作区时看不到点号目录，直接粘贴绝对路径。选本地现有目录，不要让客户端再创建工作树。三项相互独立，可以同时开始；资源有限时可按顺序启动。每项只开一次。

## 1. Codex 连接与延迟探针

`D:\tools\MahjongCopilot\MahjongCodex\.worktrees\codex`

```text
在当前工作树执行 TASK-003（Codex 连接与延迟探针）。先读 AGENTS.md、tasks/TASK-003.md、modules/codex.md 和 docs/04-contracts.md，核对分支 dev/task-003。验证本机 Codex App Server 与 ChatGPT Pro 登录路径，用合成四麻输入测试常驻单次请求、错误处理和耗时。禁止付费 API 回退或复制令牌。未登录时先做离线协议和模拟测试，列明真实验证阻塞。按卡限定范围完成实现、测试、脱敏报告、任务状态与交接，运行管理检查，只提交本任务本地变更，不合并、不推送。
```

## 2. Akagi 独立推理可行性

`D:\tools\MahjongCopilot\MahjongCodex\.worktrees\akagi`

```text
在当前工作树执行 TASK-004（Akagi 独立推理可行性）。先读 AGENTS.md、tasks/TASK-004.md、modules/akagi.md 和 docs/04-contracts.md，核对分支 dev/task-004。只读检查 D:\tools\akagi-3.10.0-windows-x64 和对应版本上游源码，验证 akagi-native 四麻 CPU 推理、权重授权和双赛制输入。不要启动代理或读取用户浏览器数据。真实模型未跑通必须明确阻塞。按卡限定范围完成实现、测试、脱敏报告、任务状态与交接，运行管理检查，只提交本任务本地变更，不合并、不推送。
```

## 3. 双端窗口捕获原型

`D:\tools\MahjongCopilot\MahjongCodex\.worktrees\capture`

```text
在当前工作树执行 TASK-005（双端窗口捕获原型）。先读 AGENTS.md、tasks/TASK-005.md、modules/capture.md 和 docs/04-contracts.md，核对分支 dev/task-005。开发仅捕获所选窗口的 Windows 原型，验证 Steam 与网页客户区裁切、DPI、丢窗及恢复。先测合成帧，无真实窗口时标记未测。不要截取整个桌面或提交真实截图。按卡限定范围完成实现、测试、脱敏报告、任务状态与交接，运行管理检查，只提交本任务本地变更，不合并、不推送。
```

## 总控回收

三项有结果后，在主目录会话粘贴以下内容。

```text
按 AGENTS.md 和 docs/05-workflow.md 检查首批 TASK-003、004、005。运行 board，对照工作树、提交、交接和真实测试证据。逐项验收并集成已通过的任务，阻塞项保留原工作树。刷新总表和进度，列出下一批可并行任务的实际目录及完整提示词。不要推送。
```
