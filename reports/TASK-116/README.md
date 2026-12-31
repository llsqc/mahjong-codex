# TASK-116 确定性合成比赛

Windows x64，Python 3.13.3 标准库。依据 docs/18-demo-records.md、044 的赛程、046 的事件投影及 105 的实体配额负例。冻结参照为 8c8abb0 的 SyntheticMatch、Simulation、Tracker 和 Transitions。全部输入由本卡生成。

## 接入与复验

在工作树根执行以下命令。调用 generate(seed, format) 得到新的可 JSON 序列化字典。seed 取无符号 64 位整数，半庄内部加 2 的 64 次方隔离序列。相同赛制及种子对应同一比赛，复现时固定 Python 版本。写单场文件使用 UTF-8 无 BOM，保留原始 events 顺序，按 match_id 和从 1 开始的 seq 关联。

~~~powershell
python -B -m unittest discover -s tests/TASK-116 -v
python -B tests/TASK-116/generate.py --count 1000
python -B -c "import sys,json;sys.path.insert(0,'tests/TASK-116');from generate import generate;print(json.dumps(generate(0,'east_only')))"
~~~

- 4 项通过，0 跳过。两赛制各取 0–9，20 个不同起手。旁路采集实际牌山，按发牌顺序独立还原四家，逐张核对手切、摸切、和牌、暗牌遮蔽、庄位、本场和分数。重复生成与 JSON 往返一致。
- 拒绝少赤、多赤、字牌超张、摸切倒序、暗摸泄漏、抢占手中没有的牌、总和不变但支付错误、次局点数错误、庄位错误及终局分错误。另测非法种子、非法赛制和种子上界。
- 1000 场各赛制 500 场，6477 局，519984 事件。只汇总并检查终分守恒及至少一人达到三万点。未对千场做 C# 回放。

## 生成边界

每局从 136 张一门一赤的实体牌预留和牌所需张数及字牌指示牌，洗余牌。52 张起手、70 张活牌、14 张王牌。允许东一一次连庄，之后均闲家自摸轮庄。偏向同一赢家以满足终局点数。无立直、供托、副露、流局、延长或荣和。限定门清自摸断幺七对子，排除顺子、五和字牌宝牌，固定 25 符 4 番。庄家自摸各付 3200，闲家自摸庄付 3200、其余各付 1600，每本场各加 100。仅 hora 的 deltas 结算一次。属于受约束随机回归，不能估算真实分布。theme 为 random，annotations 留空，不交付 117 精选库。

## C# 090 离线实测

.NET SDK 10.0.405。初版东风种子 1、分离序列后的半庄种子 3 曾出现零决策局。090 对过荣未知、动作按钮不完整等状态会抑制决策。最终筛选本人首摸后至少四张孤张，无四张同牌，幺九字牌不超过八种。重跑 20 场全部枚举完毕，128 局均有 Legal，10600 行、1124 个决策窗口。每场独立会话，模拟时钟固定零。090 只验证回放和窗口，计分与暗牌由 Python 复核。未接入实际产品、实机、日志或模型。

以下为复验用 PowerShell，使用空闲的本树 scratch/check116 目录。仅从 Git 对象导出冻结源码副本，关闭包源，临时 JSONL 每行一场，未提交桥工程或数据。

~~~powershell
New-Item -ItemType Directory scratch/check116/Bridge | Out-Null
python -B -c "import subprocess,zipfile,io;zipfile.ZipFile(io.BytesIO(subprocess.check_output(['git','archive','--format=zip','8c8abb0','dotnet/Directory.Build.props',*['dotnet/src/'+x for x in 'Domain Tiles Scoring GameState Replay'.split()]]))).extractall('scratch/check116')"
python -B -c "import sys,json;sys.path.insert(0,'tests/TASK-116');import generate as g;open('scratch/check116/20.jsonl','w').writelines(json.dumps(g.generate(i,f))+'\n' for i in range(10) for f in g.LENGTH)"
'<configuration><packageSources><clear /></packageSources></configuration>' | Set-Content -Encoding ascii scratch/check116/NuGet.Config
'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><ProjectReference Include="../dotnet/src/Replay/Replay.csproj"/></ItemGroup></Project>' | Set-Content -Encoding ascii scratch/check116/Bridge/Bridge.csproj
@"
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Replay;
int total=0,hands=0,decisions=0;
foreach(var line in File.ReadLines(args[0])){
 using var doc=JsonDocument.Parse(line);
 var rec=doc.RootElement;
 var clock=new Clock();
 var events=rec.GetProperty("events").EnumerateArray().ToArray();
 var rows=events.Select((e,i)=>new WebRow(RowKind.MjaiEvent,1,i+1,clock.Now,true,JsonSerializer.SerializeToElement(new {kind="mjai_event",@event=e})));
 var id=rec.GetProperty("match_id").GetString()!;
 await using var sim=new Simulation(rows,new TableSession(TableSourceKind.AkagiLog,1),id,rec.GetProperty("format").GetString()!,clock);
 int seq=0,n=0;
 await foreach(var turn in sim.ReadAsync(default)){
  var kind=events[seq++].GetProperty("type").GetString();
  if(turn.Legal!=null){ n++; decisions++; }
  if(kind=="end_kyoku"){ if(n==0) throw new Exception(id); hands++; n=0; }
 }
 if(seq!=events.Length) throw new Exception(id);
 total+=seq;
 Console.WriteLine(`$"{id} {seq}");
}
Console.WriteLine(`$"{total} rows {hands} hands {decisions} decisions");
class Clock:IClock {public TimeSpan Now=>TimeSpan.Zero;}
"@ | Set-Content -Encoding ascii scratch/check116/Bridge/Program.cs
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_HOME="$PWD\scratch\check116"
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
dotnet build scratch/check116/Bridge --configfile scratch/check116/NuGet.Config -p:NuGetAudit=false -v:q
dotnet scratch/check116/Bridge/bin/Debug/net10.0/Bridge.dll scratch/check116/20.jsonl
~~~
