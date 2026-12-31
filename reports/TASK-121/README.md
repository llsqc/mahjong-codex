# TASK-121 展示牌谱门禁

本卡工具验证通过，第二十批整库待总控验收。基线 c164f2c，Windows x64，Python 3.13.3 标准库，.NET SDK 10.0.405。依据 docs/18-demo-records.md，参考 044 的轮次、080 的合成对照、105/106 的边界与时序、114 的分层证据。未使用真实数据。

## 复现

在本树根运行，集成时在可信集成树根运行同一入口。

```powershell
python -B -m unittest discover -s tests/TASK-121 -v
python -B tests/TASK-121/gate.py --root .
```

需要本地 Git 对象 8c8abb0b5f6a7478911ecddc3d8e94384db5e1ed。bridge.py 在脚本所在树 scratch 临时目录 git archive 仅导出该提交 dotnet，复制 Program.cs，临时创建 net10.0 控制台引用 Replay.csproj。清空 NuGet 包源，禁用审计、遥测和工作负载更新检查，临时包目录，未需读取或修改缓存源。进程通过标准输入接收场次标识、赛制和事件，逐场重建时钟与会话，按 090 SyntheticMatch 的包装方式交给 Simulation.ReadAsync。逐条核对会话与序号，统计完整非空 Legal 窗口，每局至少一次与本人摸牌或吃碰触发序号相交。按外层一基序号关联，未调用决策服务。样本在内存生成或从 --root 下选定测试目录读取。

## 本卡实测

- unittest 共 7 项通过，无跳过。临时合成 20 场、两赛制各 10 场，120 局。真实 C# 090 返回 1908 个快照、210 个本人决策窗口。交换开局和首摸、删除开局 tehais 均在第 2 条收到 ContractException。测试用简短支付场景，不能证明和牌番符或精选主题质量。
- 上述正例用临时接口替身、模拟 DONE 卡及片段验证接线。重复主体改名并重排起手、缺片段、依赖 REVIEW 的独立反例使用回放替身，重复双方均扣除。另测 BOM、重复键、非法编码、非有限数、暗牌、赤五超额、庄次、场次不足、分数、注释越界、缺决策与主题。流局连庄算例首次少支付两根供托，被 pool 拒绝。修正为四根后通过，保留少付反例。
- 当前开发树执行 gate 命令退出 1，115–120 未集成，117 库缺失，full=0、replayed=0、passed=false。没有执行正式库验收。

## 总控接入与判读

仅对已审查的本地仓库使用 --root，入口会导入该树代码。依赖卡均须 DONE 且有对应报告。115 schema.validate 校验原记录和附加旁路注释的内存副本。116 generate 用种子 121 在两赛制各生成两次检查复现。117 matches 只接收精确的 demo-01 至 demo-20.json 名单。119 record_io.fingerprint 与忽略分数、起手及鸣牌消耗顺序的主体对照并用。120 notes.annotate 不回写原件，检查 highlight、模拟分歧和 fault。118 未冻结索引接口，暂识别 tests/TASK-118 下 JSON 对象或嵌套数组中的 partial=true 或 kind=partial、format、非空 events，按赛制与事件去重，各需至少 8 个。若交付结构不同须核对适配，缺证保持失败。

仅退出 0 且 passed=true 可作为自动门禁通过证据。full 为通过本场检查数，replayed 为回放及逐局窗口通过数，partial 与 random 单列，不能折算整场。逐场查看 matches 的 errors、snapshots、decisions，回放异常看 failed_seq。全局 errors、两项 negative 也须复核。独立核算可见牌与供托、分数衔接、庄次，流局听牌不可见时允许连庄或轮庄。多家立直与副露有事件检查，是否真实体现末局顺位、特殊牌型、故障恢复及策略理由，隐藏手牌与番符依据、近似换皮仍须结合 117/118/120 的证据人工逐场确认。未运行实机、抓窗、真实日志、账号额度、推理、网络、全局测试、推送或发布。

总控整合修订：118 片段允许以座位和局信息开头，拒绝中途重开、局末及场末，按内容去重。首次整库验收发现片段漏计和特殊局恢复注释缺失，修复后预检 20 场、18 个片段通过。
