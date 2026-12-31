"""Local task ledger. Python 3.10+, no extra packages."""
import re, sys, json, subprocess, argparse
from pathlib import Path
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
        root = R/".worktrees"/task["lane"]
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

def load():
    tasks={}
    lanes=set()
    for p in sorted((R/"tasks").glob("TASK-*.md")):
        k=p.stem
        lines=read(p).splitlines()
        require(re.fullmatch("TASK-[0-9]{3}",k) and lines[0].startswith("# "+k+" "),k+" 标题错误")
        d=dict(x.split(" ",1) for x in lines[2:7])
        state=d["状态"]
        require(state in "DONE TODO ASSIGNED ACTIVE BLOCKED REVIEW".split(),k+" 未知状态")
        require(d["优先级"] in ("P0","P1","P2","P3"),k)
        require((R/"modules"/(d["模块"]+".md")).is_file(),k+" 缺模块规格")
        lane=d["工作树"]
        if state not in ("TODO","DONE"):
            require(re.fullmatch("[a-z][a-z0-9-]*",lane) and lane not in lanes,k+" 工作树缺失或重复")
            lanes.add(lane)
        if state in ("REVIEW","BLOCKED") or (state=="DONE" and k>"TASK-002"):
            require((R/"progress/handoffs"/(k+".md")).is_file(),k+" 缺交接")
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
    rows=["# 任务总表","","主线用 python scripts/manage.py sync 同步已提交状态，手动调整主线卡后用 refresh。工作树中的总表是快照，实时状态用 board 查看。","","| 任务 | 优先级 | 状态 | 分工 | 依赖 |","|---|---|---|---|---|"]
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
def main():
    sys.stdout.reconfigure(encoding='utf-8')
    sys.stderr.reconfigure(encoding='utf-8')
    p=argparse.ArgumentParser()
    p.add_argument("command",choices=["check","board","refresh","verify","open","sync"])
    p.add_argument("task",nargs="?")
    a=p.parse_args()
    t=load()
    check_sample()
    changes = []
    if a.command in ("board","sync","verify") and git("branch","--show-current")=="main":
        changes = list(worktree_states(t))
        for k,state,root,head,dirty in changes:
            print(k,"主表",t[k]["state"],"工作树",state,head[:8],"未提交" if dirty else "已提交")
        if a.command=="verify":
            require(not changes,"工作树状态未同步，请核对后执行 sync")
    if a.command in ("refresh","sync"):
        require(git("branch","--show-current")=="main","仅总控更新")
        if a.command=="sync":
            sync_states(t,changes)
            t=load()
        (R/"tasks/INDEX.md").write_text(render(t),encoding="utf8",newline="\n")
    if a.command=="verify":
        require(read("tasks/INDEX.md")==render(t),"总表需 refresh")
    if a.command=="board":
        actual={k:state for k,state,*_ in changes}
        for k,v in t.items():
            if v["display"] not in ("WAIT","DONE"): print(k,actual.get(k,v["display"]),v["lane"],v["title"])
        for entry in git("worktree","list","--porcelain").split("\n\n"):
            root=Path(entry.splitlines()[0][9:])
            if root==R or not root.is_dir():continue
            b=git("-C",str(root),"branch","--show-current")
            print(b,root,"dirty" if git("-C",str(root),"status","--porcelain") else "clean")
            for k,v in t.items():
                file=root/"tasks"/(k+".md")
                if v["lane"]==root.name and v["state"] not in ("DONE","TODO") and file.exists():
                    print(" ",k,read(file).splitlines()[2])
    if a.command=="open":
        require(a.task in t and t[a.task]["state"]=="ASSIGNED","仅创建已分配工作树")
        require(git("branch","--show-current")=="main" and not git("status","--porcelain"),"请先提交 main 基线")
        dest=R/".worktrees"/t[a.task]["lane"]
        branch="dev/"+a.task.lower()
        require(not dest.exists(),"工作树已存在，不覆盖")
        git("worktree","add","-b",branch,str(dest),"HEAD")
        print(dest)
    print("OK",len(t),"tasks",sum(v["state"]=="DONE" for v in t.values()),"done")
if __name__=="__main__": main()
