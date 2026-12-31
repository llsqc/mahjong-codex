# TASK-224 五秒响应预算与降级

基线 77cc656e2a7768decfe5ed203c104a30f1670384，Windows x64，.NET SDK 10.0.405，net10.0。使用 080 合成东风、半庄夹具，复用 091 的 Tracker、ManualClock、手动触发计时器和模拟客户端。未新增依赖。

## 223 / 227 接线与接口缺口

新增 MahjongCodex.Decision.ResponseBudget、BudgetResult 和 Scheduler.DecideBudgetedAsync。既有 IDecision、DecideAsync、DeadlineFor 和 v1 不变。当前 Flow 仍调用旧入口，227 须显式接入。由 223 保留触发行的 row.Seen、快照和同巡 Context，按 218 注入同源 IClock 和 TimeProvider。网页沿用 093 将 turn.Deadline 作为操作截止，有更短期限则提前。绝对时间均为本机单调时间。

~~~csharp
// 触发时创建一次，跨轮询持有。
var budget = new ResponseBudget(turn, new Opportunity(context.Window, row.Seen,
    turn.Deadline, Context: context));
// 匹配结束才提交一次。由 Flow 持有 pending，后续轮询再消费。
var pending = scheduler.DecideBudgetedAsync(budget, matches, token).AsTask();
// 已完成时复核活动键、来源、绑定与撤销状态。
var result = await pending;
if (result.Advice is { } advice && advice.Key == activeKey &&
    budget.CanPresent(activeKey, clock, token))
    Show(advice);
~~~

- 等待阶段用 Remaining(clock)，为零停止。把唯一匹配作为单元素列表及时提交。预热复用或冷启动等待放在受同一 token 和 Scheduler.DeadlineFor(request) 限制的客户端内。不能在已拿到参考后先等预热再重新计时。截止缩短、切桌、失同步时取消并撤销，展示和撤销由宿主负责。
- Matcher.Feed 仅返回一个 BoundReference 或 null。暂未匹配不能立即终结。最终仍无唯一匹配传空列表，原因 missing_reference。仅上游确有多个候选时传多项，原因 ambiguous_reference。若要区分 Matcher 内部拒绝的歧义和缺失，需子总控协调匹配器扩展。本卡未改 Matcher、Flow、客户端或共享签名。
- 无合法选择、参考失效、迟到、过期、取消分别返回 no_legal_choice、invalid_reference、late_reference、expired、cancelled。其余校验拒绝或重复提交可返回 rejected。仅记录原因码。Advice.Source 区分 Cloud、Akagi 和 Offline。客户端不可用、非法回答及超时仅回退到本巡重新核对过的参考动作。无客户端时用受限的本地排序，仍要求唯一参考，缺失不显示。

## 边界与差异

- 取 Seen + 5000、快照截止和游戏截止最早值。按 108 默认预留 500 安全和 200 展示，核验严格早于 4300，游戏另扣 1500 后取早。网页 5000 对应 3500。短于 3000 时沿用 091 的短时分类，新入口直接返回合法参考，省去旧入口不等待的请求。剩余不足展示时间时不接受新参考。未指定游戏期限时仅受快照和总预算限制。
- 调度器须在展示上限前返回。展示完成允许恰好 4500，始终早于游戏及快照硬截止。超时后仅本地参考可降级，迟到结果不二次展示。旧入口保留 091 的 4500 云截止与短时行为。108 的分段目标仅作共享总时限分析，未强制按段重置或分配超时。
- 同一 Scheduler 按会话和序号隔离，沿用逐决策去重、合法集合重算、证据检查。未引入跨巡参考缓存。等待可取消，无法强制抢占同步阻塞的适配器，调用方需使用异步客户端并在展示前复核。

## 复现与结果

~~~powershell
dotnet restore dotnet/tests/Decision.Tests/Decision.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/Decision.Tests -c Release --no-restore --filter FullyQualifiedName~Task224
python scripts/manage.py check
git diff --check
git diff --cached --check
~~~

本地锁定还原 8 个项目。定向 Release 从 20/20、25/25 扩展至 27/27，无失败或跳过。VSTest 提示使用用户临时产物目录。9 个双赛制时限用例，7 个拒绝用例，短时、挂起与取消、非法与异常降级、离线排序、旧入口各 2 个，展示边界 1 个。虚拟已耗 1800 后网页仅剩 1700，重复调用未重发，超时撤销传输，取消同刻无建议。旧入口 4499 成功、4500 降级。未测真实时延、实际预热、完整装配、UI、真实日志、游戏、账号额度、推理或全局回归。未启动外部服务。
