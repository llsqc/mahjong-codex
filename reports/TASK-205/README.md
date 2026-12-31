# TASK-205 逐巡复盘 · REVIEW

cs-history / dev/task-205，基线 21548f64f7df0f3582ab2ebb0908e4d1ae38424e。Windows x64、SDK 10.0.405、net10.0-windows、WPF、xUnit 2.9.3。仅合成内存条目。按 3980c50b 的 docs/17-desktop-ui.md、静态 HTML 与 110、111 报告，以及 c164f2c1 的 docs/18-demo-records.md 对照。未执行原型。

## 入口与边界

- 206 在 UI 线程创建 MahjongCodex.Desktop.History.HistoryView(DisplayCommands commands)，放入 ViewSlots.History，并按 IDisplaySink.Present(snapshot) 发布整份快照。无兄弟卡依赖。只看 History 和 SelectedHistory，不访问实时 Position、Turn、Trial、时钟或推理端口。只有用户选择才调用 SelectHistory.Execute(HistoryKey)，缺命令禁用选择。宿主保持选择并丢弃迟到回包，切页和刷新不应发起任何决策。
- 206 先用 (match_id, seq) 定位触发事件。按场使用独立正 Generation，同代多场须把脱敏场次序号纳入 HandInstance，每次开局包括连庄各用独立局实例，Turn 为从 1 起的局内唯一决策序号。按局首次出现顺序列局、局内按 Turn 升序，界面不输出内部键或动作 ID。重复或无效键整批拒显。空选择优先保持仍存在的键，否则首局首巡；显式键缺失清详情并允许重选。Revoke 保留独立复盘，清历史传 null 或空数组。
- 历史手牌含摸牌一次，建议、来源、理由和实际动作分别取当巡证据。仅同 ID 同动作可用 Evidence.Reason 补充缺失理由。实际动作仅取 Played，按 DisplayTurn.SameMove 比较，缺值不推断。206 须预先脱敏、核实当巡证据，UI 附加拦截含斜线、反斜线、@ 或控制字符的理由，不能识别所有自然语言身份。无注释入口，不把合成 annotations 映射为真实建议或理由。不读取日志、partial 或 20 场文件。
- 低于 680 DIP 改单列下拉，宽屏 240 DIP 巡列表，行高至少 56，选择和前后按钮高 44。沿用 200 字典和 TileFace。初次 XAML 内直接引用 TileFace 出现 MC3074，改为后台按手牌填充 WrapPanel 后编译通过，未改公共工程。
- 200 没有无巡次的局目录、异步加载状态、重试命令或独立历史参考。空数组显示暂无牌局，选中键失配显示此局无记录，缺项或显式 HistoryComplete=false 标为不完整，不根据序号间隔猜测缺段。异步读失败、重试及过期回包由宿主管理。

## 离线复验

从本树根目录执行。

~~~powershell
Set-Location dotnet
$env:NUGET_PACKAGES=Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task205
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
~~~

锁定还原 4 工程成功。最终 Release 10/10 通过，失败 0，跳过 0。VSTest 提示未设置 VSTEST_ARTIFACTS_DIRECTORY，回退私有临时目录。

| 合成检查 | 预期及结果 |
|---|---|
| 局分组、乱序、跨场、跨代、连庄、前后巡 | 四组隔离，不越界，只发送目标键，通过 |
| 680 阈值、刷新、撤销、清空 | 保持选择、更新详情、零命令，空快照清除，通过 |
| 081 State/Action、082 ParityAssert | 14 张含摸牌一次，赤五与普通五不同，来源和理由逐项零差异，通过 |
| 缺证据及实时干扰 | 不借用前巡或实时手牌，不代填实打，通过 |
| 碰牌顺序 | 保留赤牌，消耗牌逆序仍相同，通过 |
| 重键、无效键、失配、默认数组 | 清除旧详情，通过 |
| 失效选择和同步回调 | 禁用、旧行无效，回调清空后不恢复，通过 |
| 3 条纯符号合成样本 | 标签不含内部键，理由拒显，通过 |

仅编译视图和测试无窗口模型。未验证窗口、视觉、键盘焦点、实际布局、辅助技术、全局快捷键、201/206 组装、真实牌局、网络、账号、额度、推理、发布或全局回归。
