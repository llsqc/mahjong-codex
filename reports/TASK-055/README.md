# TASK-055 终局比较离线报告

Windows PowerShell，Python 3.13.3，标准库与仓库模块。基线 85a4683。仅使用 053 合成输入、冻结 baseline.json、固定模拟服务及其房规。边界测试在合成输入上替换分数、庄家、局程、规则或已知字段，沿用动作形状，仅验证条件推演。

```powershell
Set-Location 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\endgame'
$python = 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env\.venv\Scripts\python.exe'
& $python -B -X utf8 -m unittest discover -s tests/TASK-055 -v
& $python -B -X utf8 -m unittest discover -s tests/TASK-053 -v
& $python -B scripts/manage.py check
git diff --check
git diff --cached --check
```

预期与结果一致。055 通过 8/8，053 回归通过 9/9。管理检查 OK 59 tasks 39 done。首次把 Fact 对象直接放入 Request 报 ValueError object，已通过 v1_facts() 输出普通字典修复。六个基线样本均验证合法全集匹配与 Request JSON 往返。

## 基线与本卡分别比较

053 原模拟按东风东四、半庄南四各重放以下三例。逐行比对输入、动作、交付、目标命中与冻结记录，6/6 一致。原模拟在此子集目标命中 2/6。055 输出证据与取舍，不产生交付动作，无新命中率。

| 场景 | 053 每种赛制的模拟结果 | 055 每种赛制的比较 |
| --- | --- | --- |
| narrow | 立直舍 9m，未命中手切 6s | 领先 1000。立直成立后 30000 同分，按座次仍第一，逆转优先序则第二。默听保留 31000 和改打机会，未承诺有役。两者舍 9m 对座位 1 危险度均估高，若当场放铳支付 1000 则终局第二。舍 6s 对该家为现物，退至一向听 |
| direct | 荣和命中 | 直击座位 1 收 1300，30500 对 29900，第二升第一终局。换座位 2 放铳仅为假设 |
| indirect | 荣和未命中争一过牌标签 | 座位 2 放铳后 30500 对 31200，终局第二。保二、避四可兑现。争一可权衡放弃第二，临时振听至下次摸牌，后续再和与失位未知。假设同基本点直击才升第一 |

另验半庄东四进局、庄家和牌连庄、未达返分延长、延长局终止、同分次序、本场与供托一次入账、无牌可摸、立直过荣本局振听、未知立直状态、普通 pass 和重复 ID。

## 接入边界

从 src.decision.endgame 导入 compare，传入同一时点完整合法动作、State、Rules、目标和已核实的 scoring=Events(...)，可带可见 events。返回值的 v1_facts() 用于 Request.facts，strategy 仅按动作 ID 本地解释。目标依次为争一、保二、避四，比较对象取排除自身后第 1、2、3 名。反事实从相同基本点更换付款者，直击时选排名最靠前的其他对手作为非直击示例。

确定结算限单家荣和且输入充分。未给计分上下文、里宝未知或局界无法确认时不报确定名次。立直成立后扣棒为条件算术，宣言牌当场放铳按尚未交棒推演。风险示例取 034 参考打点第一档加本场，标 estimate，不代表下限、概率或预测。仅对已知立直家展开舍牌风险。无多响、全局期望、真实房规验证、公共收集器接线或新理由交付验证。未运行视觉、捕获、游戏、真实 Akagi、云端与额度请求。
