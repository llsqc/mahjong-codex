"""Local task ledger. Python 3.10+, no extra packages."""
import re, sys, json, subprocess, argparse
from pathlib import Path
if __package__:
    from . import scopes, governance as gov
else:
    import scopes, governance as gov
R = Path(__file__).resolve().parents[1]
def git(*args):
    return subprocess.check_output(["git","-C",str(R),*args],encoding="utf8").strip()
def require(ok, message):
    if not ok:
        raise SystemExit(message)
def read(name):
    return (R/name).read_text(encoding="utf-8-sig")

def worktree_states(tasks):
    """Match open reservations by registered directory AND exact task branch."""
    roots = {}
    for entry in git("worktree","list","--porcelain").split("\n\n"):
        fields = dict(line.split(" ",1) for line in entry.splitlines() if " " in line)
        if "worktree" in fields:
            roots[Path(fields["worktree"]).resolve()] = fields
    for key, task in tasks.items():
        if task["state"] in ("DONE", "TODO"):
            continue
        root = scopes.tree_dir(R,git)/task["lane"]
        info = roots.get(root.resolve())
        if not info or not root.is_dir():
            continue  # clean clone or assigned before worktree creation
        require(info.get("branch") == "refs/heads/dev/"+key.lower(),key+" 工作树分支不符")
        card = root/"tasks"/(key+".md")
        require(card.is_file() and not card.is_symlink(),key+" 缺工作树卡")
        lines = read(card).splitlines()
        require(len(lines)>=7 and lines[0].startswith("# "+key+" ")
                and lines[6]=="工作树 "+task["lane"],key+" 工作树卡不符")
        state = lines[2].removeprefix("状态 ")
        require(lines[2]=="状态 "+state and state in ("ASSIGNED","ACTIVE","BLOCKED","REVIEW"),
                key+" 工作树状态无效，只有总控可验收 DONE")
        if state != task["state"]:
            dirty = bool(git("-C",str(root),"status","--porcelain"))
            yield key, state, root, info["HEAD"], dirty

def sync_states(tasks, changes):
    # Preflight the entire batch before changing any files.
    updates = []
    for key,state,root,head,dirty in changes:
        require(not dirty,key+" 工作树未提交，先核对")
        path = "tasks/"+key+".md"
        require(not git("status","--porcelain","--",path),key+" 主线卡有修改")
        if state in ("REVIEW","BLOCKED"):
            handoff = "progress/handoffs/"+key+".md"
            require((root/handoff).is_file(),key+" 分支缺交接")
            require((R/handoff).is_file(),key+" 请先核对并补充主线交接")
        require(git("-C",str(root),"rev-parse","HEAD")==head,key+" 分支已变动")
        body = read(path).splitlines()
        body[2] = "状态 "+state
        updates.append((R/path, "\n".join(body)+"\n"))
    for path,body in updates:
        path.write_text(body,encoding="utf8",newline="\n")

def load(root=None):
    root=root or R
    tasks={}
    lanes=set()
    for p in sorted((root/"tasks").glob("TASK-*.md")):
        k=p.stem
        lines=read(p).splitlines()
        require(re.fullmatch("TASK-[0-9]{3}",k) and lines[0].startswith("# "+k+" "),k+" 标题错误")
        d=dict(x.split(" ",1) for x in lines[2:7])
        state=d["状态"]
        require(state in "DONE TODO ASSIGNED ACTIVE BLOCKED REVIEW".split(),k+" 未知状态")
        require(d["优先级"] in ("P0","P1","P2","P3"),k)
        require((root/"modules"/(d["模块"]+".md")).is_file(),k+" 缺模块规格")
        lane=d["工作树"]
        if state not in ("TODO","DONE"):
            require(re.fullmatch("[a-z][a-z0-9-]*",lane) and lane not in lanes,k+" 工作树缺失或重复")
            lanes.add(lane)
        if state in ("REVIEW","BLOCKED") or (state=="DONE" and k>"TASK-002"):
            require((root/"progress/handoffs"/(k+".md")).is_file(),k+" 缺交接")
        tasks[k]=dict(title=lines[0].split(" ",2)[2],state=state,lane=lane,priority=d["优先级"],deps=[] if d["依赖"]=="-" else d["依赖"].split())
    require(len(tasks)>=41,"任务库不完整")
    seen=set()
    def visit(k,path):
        require(k in tasks,"缺失依赖 "+k)
        require(k not in path,"循环依赖 "+k)
        if k in seen:return
        t=tasks[k]
        for dep in t["deps"]: visit(dep,path+[k])
        ready=all(tasks[j]["state"]=="DONE" for j in t["deps"])
        require(t["state"]=="TODO" or ready,k+" 前置任务未完成")
        t["display"]=("READY" if ready else "WAIT") if t["state"]=="TODO" else t["state"]
        seen.add(k)
    for k in tasks: visit(k,[])
    return tasks
def render(tasks):
    rows=["# 任务总表","","集成分支用 sync 同步已提交状态，手动改卡后用 refresh。实时跨路线状态用 python scripts/manage.py board --all 查看。","","| 任务 | 优先级 | 状态 | 分工 | 依赖 |","|---|---|---|---|---|"]
    for k,t in tasks.items():
        rows.append("| [{} {}]({}.md) | {} | {} | {} | {} |".format(k,t["title"],k,t["priority"],t["display"],t["lane"]," ".join(t["deps"]) or "-"))
    return "\n".join(rows)+"\n"
def check_sample():
    x=json.loads(read("contracts/example.json"))
    require(x["schema_version"]==1 and x["mode"]=="deep","版本或模式")
    s=x["state"]
    require(len(s["scores"])==len(s["discards"])==4 and len(s["hand"])==14,"样例快照")
    require(s["match_format"] in ("east_only","hanchan","unknown"),"赛制")
    a=[m["id"] for m in x["actions"]]
    require(len(set(a))==len(a) and len(a)>1,"动作 ID")
    for m in [x["akagi"],x["answer"]]:
        require(m["decision_id"]==x["decision_id"] and m["action_id"] in a,"过期或非法建议")
    require(set(x["answer"]["fact_ids"])<=set(x["facts"]),"无效事实")
def subset(tasks, registry, name):
    return {k:v for k,v in tasks.items() if scopes.owner(registry,k)==name}


def index(tasks, registry, name):
    if name=="control":
        return R/"tasks/INDEX.md",render(tasks)
    body=render(subset(tasks,registry,name)).replace("# 任务总表","# "+name+" 路线看板")
    return R/"management/boards"/(name+".md"),body.replace("](TASK-","](../../tasks/TASK-")


def board(tasks, registry, name, trees, rules):
    if not registry[name].get("enabled", True):
        print(name, "未启用")
        return
    root=trees/name
    if root.is_dir() and (root/".git").is_file():
        require(git("-C",str(root),"branch","--show-current")=="integration/"+name,"管理树分支不符")
        print(name,git("-C",str(root),"rev-parse","--short","HEAD"),
              "dirty" if git("-C",str(root),"status","--porcelain") else "clean")
        tasks=load(root)
    else:
        print(name,"本地快照")
    part=subset(tasks,registry,name)
    actual={}
    for k,state,root,head,dirty in worktree_states(part):
        actual[k]=state
        print(k,part[k]["state"],"->",state,head[:8],"未提交" if dirty else "已提交")
    for k,v in part.items():
        if v["display"] not in ("WAIT","DONE"):
            tree=trees/v["lane"]
            flag=""
            if v["state"]!="TODO":
                flag="missing" if not (tree/".git").is_file() else (
                    "dirty" if git("-C",str(tree),"status","--porcelain") else "clean")
            print(k,actual.get(k,v["display"]),v["lane"],flag,v["title"],rules["frozen"].get(k,""))
    print(name,len(part),"tasks",sum(v["state"]=="DONE" for v in part.values()),"done")


def main():
    sys.stdout.reconfigure(encoding="utf8")
    sys.stderr.reconfigure(encoding="utf8")
    p=argparse.ArgumentParser()
    p.add_argument("command",choices="check board refresh verify open sync ready assign audit next sessions bind unbind accept handover".split())
    p.add_argument("task",nargs="?")
    p.add_argument("--scope")
    p.add_argument("--all",action="store_true")
    p.add_argument("--lane")
    p.add_argument("--session")
    p.add_argument("--sha")
    a=p.parse_args()
    cmd,key=a.command,a.task
    registry,roles=scopes.policy(R)
    t=load()
    check_sample()
    rules,orders=gov.policy(R,registry,t)
    branch=git("branch","--show-current")
    trees=scopes.tree_dir(R,git)
    current=branch.removeprefix("integration/") if branch.startswith("integration/") else None
    name=a.scope or current or "control"
    require(name in registry,"未知路线")
    require(not a.all or (cmd=="board" and not a.scope),"--all 仅用于全局看板")
    if cmd=="handover":
        require(not key and not a.scope, "handover 核对全部树")
        return gov.handover(git)
    if cmd in ("sessions","bind","unbind"):
        require((cmd=="sessions") == (key is None), "核对会话参数")
        return gov.sessions(trees,registry,t,rules,git,load,cmd,key,a.session)
    require((cmd in ("assign","open","audit","accept"))==(key is not None),"核对任务参数")
    require(not key or key in t,"未知任务")
    part=subset(t,registry,name)
    if cmd=="board":
        print("可派单路线",", ".join(rules["dispatch"]) or "无")
        for route in (registry if a.all or not (current or a.scope) else [name]):
            board(t,registry,route,trees,rules)
        return
    if cmd not in ("check","verify","ready"):
        scopes.authorize(registry,roles,name,branch,cmd,key)
        gov.gate(rules,orders,name,key,cmd)
        if cmd in ("assign","open","accept","sync"):
            gov.current(git, name)
        if cmd in ("assign","open","accept"):
            if cmd in ("assign","open"):
                local=trees.parent/"scratch/session-bindings.json"
                require(local.is_file() and name in gov.read(local),"请先绑定所属管理会话")
            for reviewer in orders[key]["reviews"]:
                require(registry[reviewer].get("enabled",True), "复核路线未启用 "+reviewer)
    if cmd=="ready":
        for k,v in part.items():
            if v["display"]=="READY" and not gov.block(rules,name,k): print(k,v["title"])
    if cmd=="next":
        for lo,hi in registry[name]["ranges"]:
            for n in range(lo,hi+1):
                candidate=f"TASK-{n:03}"
                if candidate not in t:
                    print(candidate)
                    return
        raise ValueError("编号已满")
    if cmd=="assign":
        lane=a.lane or ""
        require(t[key]["display"]=="READY","前置未完成或已经派单")
        require(re.fullmatch("[a-z][a-z0-9-]*",lane) and lane not in registry
                and not (trees/lane).exists() and all(v["lane"]!=lane for v in t.values()),"无效或重复工作树")
        require(not git("status","--porcelain"),"请先提交委托及任务卡")
        require(lane not in {row[1] for row in gov.slots(trees,registry,t,git,load).values()},"跨路线工作树重复")
        path=R/"tasks"/(key+".md")
        lines=read(path).splitlines()
        lines[2]="状态 ASSIGNED"
        lines[6]="工作树 "+lane
        path.write_text("\n".join(lines)+"\n",encoding="utf8",newline="\n")
    if cmd in ("open","audit","accept"):
        dest=trees/t[key]["lane"]
        ref="dev/"+key.lower()
        if cmd=="open":
            require(t[key]["state"]=="ASSIGNED" and not git("status","--porcelain"),"先提交派单")
            require(not dest.exists() and dest.name not in registry,"工作树被占用")
            require(not git("for-each-ref","--format=%(refname)","refs/remotes/origin/"+ref),
                    "已有远端任务分支，请核对恢复")
            git("worktree","add","-b",ref,str(dest),"HEAD")
            print(dest)
        else:
            require(t[key]["state"]=="REVIEW" and (dest/".git").is_file(),"缺 REVIEW 或开发树")
            require(not list(worktree_states({key:t[key]})) and not git("-C",str(dest),"status","--porcelain"),"开发树有变动")
            sha=git("rev-parse",ref)
            paths=git("-c","core.quotePath=false","diff","--no-renames","--name-only","-z","HEAD..."+sha).strip("\0").split("\0")
            for entry in git("--literal-pathspecs","ls-tree","-r",sha,"--",*paths).splitlines():
                require(entry.startswith("100644 "), "拒绝链接或特殊文件")
            require(git("-C",str(dest),"branch","--show-current")==ref and
                    git("-C",str(dest),"rev-parse","HEAD")==sha,"开发树不符")
            require(key in orders, "缺委托")
            gov.check_paths(registry,name,key,orders[key],paths)
            require(git("show",sha+":tasks/"+key+".md").splitlines()[3:7] ==
                    read("tasks/"+key+".md").splitlines()[3:7], "任务元数据变更")
            if cmd=="accept":
                require(a.sha==sha and not git("status","--porcelain"),"需干净集成树与完整审核 SHA")
                gov.evidence(git,key,sha,name,orders[key])
            print(ref,sha,len(paths),"paths")
    if cmd=="sync":
        changes=list(worktree_states(part))
        for changed,*_ in changes:
            require(changed not in rules["frozen"],"冻结任务禁止同步 "+changed)
        sync_states(t,changes)
    if cmd in ("sync","refresh","assign"):
        path,body=index(load(),registry,name)
        path.parent.mkdir(exist_ok=True)
        path.write_text(body,encoding="utf8",newline="\n")
    if cmd=="verify":
        require(name==(current or "control"),"请在所属集成树验证")
        if current:
            require(not list(worktree_states(part)),"请核对并同步工作树")
        path,body=index(t,registry,name)
        require(path.exists() and read(path)==body,"需 refresh")
    print("OK",cmd,name)


if __name__=="__main__":
    try:
        main()
    except (ValueError, KeyError, OSError, subprocess.CalledProcessError) as error:
        raise SystemExit(str(error))
