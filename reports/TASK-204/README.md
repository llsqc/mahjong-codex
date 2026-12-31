# TASK-204 偏好设置 · REVIEW

dev/task-204，cs-preferences，基线 21548f64f7df0f3582ab2ebb0908e4d1ae38424e。按 3980c50b37aab23753a620f7fcb9529603041725 逐一 git show 读取 docs/17-desktop-ui.md、prototypes/desktop/index.html、reports/TASK-110/README.md、reports/TASK-111/README.md。以 17 为准，HTML 仅静态参考。沿用 081 TableSourceKind、082 ParityAssert、094 设置及 200 展示端口和主题。

## 206 接线

- UI 线程创建 MahjongCodex.Desktop.Preferences.PreferencesView(commands)，放入 ViewSlots.Preferences，并向 IDisplaySink.Present 传整份快照。Preferences 用 DesktopSettings.Load(file).ToPreferences()，不要发送路径。相同偏好刷新保留草稿，偏好改变重新载入，空偏好回到默认。页内仅预览普通巡布局及不透明度，缺证据显示未知。自动展开、试打隔离、截止和撤销沿用 200，运行时属于 202/206。
- SavePreferences 是同步 ICommand，接收已验证 DisplayPreferences。缺命令禁用，CanExecute 为假不提交。宿主调用 DesktopSettings.SavePreferences(file, p)，成功后发布返回值的 ToPreferences()。异常用 SettingsException 报错，不能静默失败或异步返回成功。损坏、重复、未知版本及替换失败保留原文件，宿主应显示中文错误，待用户明确选择备份及恢复。恢复默认仅改草稿，清来源和赛制。取消回到最近已保存值。启动另行确认目标，切源按 096 撤销旧会话。
- 旧构造、Load/Save、Effective、SettingsWindow、SettingsViewModel.Confirm 保留。v1 仍为原五字段，读取不改写。WithPreferences 或 SavePreferences 显式升为 v2，追加 source、match_format、layout、opacity、toggle_layout_key、toggle_visibility_key、hide_key。枚举用名，预算 1–5000 毫秒，普通巡 Compact，不透明度 0.5–1，默认取 1。路径留在本地，沿用旧窗口编辑。旧程序不能读 v2，切换前应保留 v1 副本。运行 Effective 仍固定深度和均衡。
- 明确启用后，宿主在 UI 线程持有 new PreferenceHotkeys(registrar, p, commands, isCurrent)。IHotkeyRegistrar.Register 返回 IDisposable，冲突返回 null。仅绑定 ToggleLayout、ToggleVisibility、Hide。V/H/Esc 可换成 A–Z 或 Esc，忽略大小写。宿主提供实时有效性检查，包含世代、目标、焦点、同步、连接、停止、期限及输入编辑状态。失效、换键、关闭先 Dispose，旧回调失效。部分注册失败回收已注册键，释放异常汇总后须暂停。宿主负责换键失败时恢复旧注册，避免保存未能应用的绑定。不含系统注册、输入模拟和游戏命令。

## 离线复现

Windows x64，.NET 10，在本树 dotnet 目录运行。

~~~powershell
$env:NUGET_PACKAGES=(Join-Path (Get-Location).Path '../scratch/packages')
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task204
~~~

锁定还原通过。首次 XAML 编译 MC3050，布局改用索引绑定。最终 Release 视图编译通过，20 通过、0 失败、0 跳过。VSTest 提示临时目录回退。仅本树 scratch 合成配置、假命令和假注册器。

| 范围 | 用例数 | 证据 |
|---|---:|---|
| 配置 | 8 | ParityAssert 对照 v1 默认 JSON，迁移、路径保留、两来源赛制、Effective、旧确认、六种损坏输入、替换失败与新键冲突 |
| 草稿 | 9 | 恢复、取消、空数据、页内预览无外部命令、撤销刷新、提交规范化、六类非法预算、异常投影、命令缺失禁用及写失败 |
| 注册 | 3 | 默认映射、改键冲突、部分回滚、禁用、失效、重复释放、释放异常和迟到回调 |

根目录执行 python scripts/manage.py check、git diff --check、git diff --cached --check。无公共接口、依赖或锁文件改动。未运行其他测试、HTML、窗口、图像、全局热键或实机。运行时 XAML、尺寸、键盘焦点、输入法、读屏、宿主接线和真实撤销时序未验。未读取真实日志，未联网、访问账号额度、推理、发布或推送。
