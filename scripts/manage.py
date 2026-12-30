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
    rows=["# 任务总表","","由主分支运行 python scripts/manage.py refresh 生成。工作树中的总表是分配时快照，实时状态用 board 查看。","","| 任务 | 优先级 | 状态 | 分工 | 依赖 |","|---|---|---|---|---|"]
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
    p.add_argument("command",choices=["check","board","refresh","verify","open"])
    p.add_argument("task",nargs="?")
    a=p.parse_args()
    t=load()
    check_sample()
    index=render(t)
    if a.command=="refresh":
        require(git("branch","--show-current")=="main","仅总控更新")
        (R/"tasks/INDEX.md").write_text(index,encoding="utf8",newline="\n")
    if a.command=="verify":
        require(read("tasks/INDEX.md")==index,"总表需 refresh")
    if a.command=="board":
        for k,v in t.items():
            if v["display"] not in ("WAIT","DONE"): print(k,v["display"],v["lane"],v["title"])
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
