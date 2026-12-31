# TASK-080 Python 合成行为基线

## 结果

Windows PowerShell 环境，Python 3.13.3，标准库和本树旧业务代码。开发起点 dev/task-080 的 5bde323。对照提交 a505fbfccfe48917462103a1d20c98828f910412，执行 `git diff --stat a505fbf -- src contracts/example.json` 无输出。复现前先确认该差异仍为空，导出器从当前树导入代码，基线号固定，不自动切换版本。

在 cs-fixtures 根目录执行以下命令。前两次写入仅覆盖本卡 JSON。总控只读复验可从 --check 开始。

```powershell
python -m migration.export
$first = Get-FileHash migration/fixtures/*.json
python -m migration.export
$second = Get-FileHash migration/fixtures/*.json
Compare-Object $first $second -Property Path,Hash
python -m migration.export --check
python -m unittest discover -s tests/TASK-080 -v
```

两次各 53 例、12 个模块文件和一份清单，路径及 SHA-256 比较结果为空。两次清单摘要均为 `4051af94537b3df14e9a18838cef924999b84e034bfc33d7447c16bec733e021`。--check 在内存重建并逐字节比较全部 JSON，差异 0。单卡 13/13 通过，含从 JSON 重新执行 53 例、两次内存生成、清单校验和独立语义断言。未改 Python 业务代码或公共依赖。

## 081 和 082 读取约定

- 从 [manifest.json](../../migration/fixtures/manifest.json) 的 modules 按相对文件名读取数组，先核对字节摘要、条数和全局唯一 id。schema_version 为清单格式版本。每例有 baseline、module、source、tags、normalization、input 和 expected。source 标明 Python 调用点，牌局来源另见 sources 的两个键。种子固定 0，全部输入显式构造，无随机抽样。
- 081 先用 domain.legacy 分开构造 request 和 answer，保留字符串事实、remaining 的显式 null 和动作序。unknown 可进 State，非法请求编号返回 decision_id。rules 的 tie_order 按数组顺序读。同一东四局，东风结束、半庄转南一、未知赛制不推断。动作只有 complete 为真才可直接使用。
- 082 使用 System.Text.Json 解析，按 id 定位，递归比较 expected。对象按键名排序，数组不去重不重排，仅集合升序，枚举取值，保留 null 与缺字段的区别，数字精确，无浮点容差。建议用 actions.calls_red 的 consumed、score.ron_red_east_only 的 deltas、sources.pon_hanchan 的 actions 验证首差路径。导出字节采用 UTF-8 无 BOM、两空格缩进、LF 结尾；摘要针对原文件。
- guard、state、match 分开重放，rows 与 now 同下标逐条输入。seen、now、ttl、deadline 为单调秒，ts_ms 为事件毫秒。guard 直接记录各行 op、allow 和 reason。state 记录前缀源序号、末事件和可用决策状态，异常只留错误码。match 对每个事件调用 Tracker，快照可用时截止为 seen + ttl，响应沿用该窗口，逐行输出窗口编号及可空参考。拒绝不捏造原因。
- 双赛制同牌跨巡使用两次 5pr，自摸后手中为 0p。第一巡匹配后实际摸切，三家摸打，第二巡拒绝旧时间戳，接受新响应。两次编号分别为 synthetic/1/2 和 synthetic/1/10。前一巡未配对时第二巡也不接受。建议先到只配一次。
- sources 从 AkagiLog 事件推进至本人碰白后的出牌窗口，SteamVision 用独立手写的结构化 State、窗口与规则枚举。两路比较整个 state 和完整有序 actions，含赤五、副露、被鸣牌标记、四家分数。测试还将视觉侧 0m 改为 5m 验证能检测分歧。未比较建议来源。
- decision 用 Tracker 和 Matcher 得到快照与参考，再交 Session。固定时钟从 10 秒起，QueueExecutor 在首轮和次轮 poll 前各 drain 一次，再 poll 确认没有重复。MockCodex 正常延迟 0，取消延迟 0.125 秒并回调 cancel，超时延迟 4.5 秒，过期时截止等于开始时间。delivered 仅含带动作的交付，result 为终态。cloud 为模拟返回的业务标签。两赛制均缺参考或过期零请求，取消零动作，超时仅参考兜底一次。

## 旧测试组对应与保留理由

按 tests 下现有组登记。下表为代表样本映射，保留旧测试的穷举、故障和集成覆盖。本次没有运行旧组。

| 旧组 | 080 样本数或保留理由 |
|---|---|
| 007、002 契约 | domain 3，test_v1 |
| 015 | rules 3，test_east_four |
| 016、017、031 | shanten 4、ukeire 2，test_tiles。并发缓存留 083/088 |
| 018、019 | actions 5、score 6，动作顺序、赤牌消费、振听、番符、无役、支付 |
| 023、024、072 | verify 4、decision 10，非法动作、陈旧编号、缺事实及模拟调度 |
| 008、074 | state 3、sources 2，逐巡和双来源。完整回放留 089/090 |
| 075、076 | match 7、guard 4，跨巡、响应先到、失同步、轮换、历史、过期 |
| 073、077 | 保留文件半行与整链路测试给 084/093，080 从合成行开始 |
| 003、022、068 | 保留协议与压缩用例给 086，连接探针不重跑 |
| 004、021、063、065、066、071 | 进程、模型及常驻行为留 085/096，080 无 worker |
| 005、010、025 | 捕获、区域与窗口留 094–096，遵守暂停 |
| 020、033、034、045、058、061 | 风险、搜索、缓存调度留 088/091 |
| 032、042、047、055、056、060、067 | 记忆、策略、特殊动作和完整调度留 089/091 |
| 027、044、046、059、062 | 诊断、整局、复杂鸣牌与生命周期留 090 |
| 009、043、048、049、053、054、064 | 性能、耐久、故障和质量基准留 097，禁止重跑 009 活动 |
| 050、052、057 | 手动输入和配置留 089/094/096 |
| management、006、051、069 | 管理、环境、打包与发布检查由总控和 079/098 保留 |

## 未验与限制

无真实日志、文件监听、捕获、识别、界面、账号、额度、外部推理、实机性能或 C# 验证。未引用 078。Tracker 遇不确定特殊动作会抑制窗口，不能从 null 推断无合法动作。Matcher 和 verify 对部分拒绝只返回 null。按原行为保留，未修改期望。仅运行卡片允许的 Python 导出和单卡测试，未运行管理脚本、全局测试或其他卡。无阻塞，待总控复验。
