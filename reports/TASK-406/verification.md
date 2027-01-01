# TASK-406 练习桌操作窗口定向复测

基线 8914472828f2582daaa177bdb7b14de25f457a2c。Windows x64，.NET 10，锁定还原仅本机离线源。工作树根执行以下命令。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/local"
$env:DOTNET_CLI_HOME="$PWD/scratch/local"
$env:DOTNET_NOLOGO="1"
New-Item -ItemType Directory -Force scratch | Out-Null
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
foreach($p in 'GameState','Scoring'){dotnet restore dotnet/tests/$p.Tests --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false}
foreach($p in 'GameState','Scoring'){dotnet test dotnet/tests/$p.Tests --no-restore -v:q}
~~~

锁定还原通过。先跑原测试 GameState 29/29、Scoring 66/66。最终 GameState 48 通过、Scoring 68 通过，共 116 项，0 失败、0 跳过。SDK 首次提示工具路径与工作负载验证，未做全局设置或更新。测试宿主提示 VSTEST_ARTIFACTS_DIRECTORY 未设置并回退默认临时目录。

## 调用约定与证据

- Tracker.PracticeOperations 显式启用，默认关闭，旧 Tracker、PracticeCalls 和 Rules.Inspect / Enumerate 的按钮校验不变。新增 Rules.DerivePractice 仅供有可信前缀和过和状态的练习链路。取 Snapshot.Legal 和同巡 Context，Window.Buttons 始终为空，动作是本地规则推导。单项强制动作仍有 Key，纯过不建窗。本人摸牌可直接舍牌，反应窗口有可选动作时附 pass。用快照原有时限，不推测用户点击。
- 以相同前缀计算首巡、一发、两立直、海底和杠相关役。合法集沿用 web 严格食替与立直暗杠听牌集合不变规则。实际本人动作按牌码、目标、摸切、消费牌校验，允许消费牌次序变化。reach、reach_accepted、dora 标记不重复发窗，保留内部核对依据。一炮多响可沿用同一舍牌。历史行只更新状态，不暴露实时窗口。
- 本人自舍振听按含被鸣牌的牌河检查。错过待牌沿用 Scoring 的历史口径，包括无役结构待牌，抢杠只计可荣机会。后续非和牌行动证实窗口结束后记录临时或立直振听，本人下次摸牌只清除临时状态。新局重置。首巡九种九牌、缺少指示牌等不发布不完整动作，抢杠在新指示牌揭示前计算。
- 合成测试覆盖东风与半庄五种吃法、赤五和食替，碰后加杠、明杠岭上、暗杠限制、加杠与国士抢暗杠、立直成立后的强制动作、过和解除与永久振听、自摸、无役、九种九牌、旧行为与失同步。未接入网页、独立 QA 样本、界面或整包，未验实机按钮与真实规则差异。仅用合成输入，未读实机文件、未使用模型、网络或真实推理。
