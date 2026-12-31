# TASK-056 离线核验

在 Windows PowerShell 环境使用共享只读 Python 3.13.3 和项目本地模块，未安装依赖。基线 85a4683，分支 dev/task-056。仅使用合成快照、合成事件及原有脱敏夹具。

## 复现

```powershell
Set-Location 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\special'
$py='D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env\.venv\Scripts\python.exe'
$env:PYTHONDONTWRITEBYTECODE='1'
$env:PYTHONPATH='.'
& $py -m unittest discover -s tests/TASK-056 -v
foreach ($id in '024','042','045','047','053') {
    & $py -m unittest discover -s "tests/TASK-$id" -q
}
& $py scripts/manage.py check
git diff --check
git diff --cached --check
```

## 预期与结果

| 套件 | 预期 | 实际 |
|---|---|---|
|056|同动作证据、降级、合法过牌单次交付|8/8 OK|
|024|旧核验与兜底|11/11 OK|
|042|离线整合|17/17 OK|
|045|缓存复用|6/6 OK|
|047|战略理由、原字数约束|9/9 OK|
|053|质量基线不变|9/9 OK|

真实执行本地 Replay、Offline、合法枚举、collect、verify 和调度。模拟参考首选吃，模拟应答选过牌并引用吃牌事实、附 80 字虚假理由。结果只交付一次过牌，引用仅剩该动作的 special 事实，显示“过牌。放弃荣和后临时振听，自己下次摸牌前不能荣和。”。编号贯穿本地阶段，测试核对 akagi、local、cloud、validate 四阶段记录。虚拟时钟固定在启动后 125 ms，阶段耗时均为 0 ms，cloud 为模拟来源标签，不能用于真实延迟评估。

另核验拒绝 81 字、篡改文本/精度/座位/动作、无替代项、赤牌与摸切身份、吃碰及三种杠、立直与默听、河中和新舍待牌。无荣和候选时不推断漏和，没有据此断言无振听。已立直漏和限制至本局结束，未知立直状态保留期限未知。默听只说明换牌空间，不推断役或和牌资格。

## 范围

沿用 v1 和公开调用，事实键 special.<动作ID>。调用者仍须提供本轮独立确认的完整合法动作；核验器不能从请求自行证明按钮、历史或和牌资格。测试中和牌资格回调、参考与应答均为模拟。未验证真实服务、游戏、视觉、捕获或窗口，不涉及 TASK-055。无全量测试或线上质量结论。
