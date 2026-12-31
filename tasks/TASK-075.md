# TASK-075 Akagi 参考动作与触发事件匹配

状态 DONE
优先级 P0
模块 akagi
依赖 TASK-007 TASK-008 TASK-018 TASK-021 TASK-056
工作树 webmatch

## 目标
将 bot_reaction 与触发事件唯一绑定，按合法动作签名生成同编号 Reference。先到建议短时暂存，禁止简单最近邻。 先读 [公共接口](../docs/12-web-contract.md) 与 [版本调研](../docs/11-akagi-web.md)。

## 写入范围
src/web/match/、tests/TASK-075/、reports/TASK-075/、本卡和 progress/handoffs/TASK-075.md。其他变更交总控。

## 验收
前后错序、重复同牌、异座位、跨巡、取消、立直后舍牌、鸣杠、none、非法动作及过期，歧义不得返回建议。 仅限本卡测试，记录复现命令、环境与限制。禁止真实 Codex、账号与额度查询。

## 进度
第十五批独立工作树 .worktrees/webmatch，只用合成数据和模拟客户端，不读真实日志，不调用其他同批分支。

已完成 Matcher 和 20 项合成离线测试，全部通过。等待总控验收。[报告](../reports/TASK-075/README.md) · [交接](../progress/handoffs/TASK-075.md)

总控离线验收通过。触发事件与合法动作匹配 20 项通过。 真实联调待 078。
