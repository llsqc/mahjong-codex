"""Controller-only, pinned offline acceptance and reversible worktree retirement."""
import argparse
import json
import re
import subprocess
import sys
import uuid
from pathlib import Path

import manage as m
import scopes
import governance as gov


def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args], encoding="utf8").rstrip("\n")


def ensure(ok, reason):
    if not ok:
        raise ValueError(reason)


def plan(config, key, tasks, changed):
    profile = config["profiles"].get(key)
    ensure(profile, "No approved offline profile")
    selected = set(profile)
    for prefix, suites in config["paths"].items():
        if any(p.startswith(prefix) for p in changed):
            selected.update(suites)
    todo = list(tasks[key]["deps"])
    seen = set()
    while todo:
        dep = todo.pop()
        if dep not in seen:
            seen.add(dep)
            todo.extend(tasks[dep]["deps"])
    selected.update(seen.intersection(config["offline"]))
    ensure(selected.issubset(config["offline"]), "Unapproved regression suite")
    return [key, *sorted(selected), "management"]


def test(root, suite):
    path = root/"tests"/suite
    ensure(path.is_dir(), "Missing suite "+suite)
    code = ("import unittest,sys; s=unittest.defaultTestLoader.discover(sys.argv[1]);"
            "r=unittest.TextTestRunner(verbosity=0).run(s);"
            "sys.exit(not (r.testsRun and r.wasSuccessful() and not r.skipped))")
    subprocess.run([sys.executable, "-B", "-c", code, str(path)], cwd=root, check=True, timeout=240)


def clean(root, ignored=False):
    opts = ["--ignored"] if ignored else []
    ensure(not git(root,"status","--porcelain","--untracked-files=all",*opts), "Dirty tree "+str(root))


def require_tree(root, ref, sha):
    ensure((root/".git").is_file() and not root.is_symlink()
           and Path(git(root,"rev-parse","--show-toplevel")).resolve()==root.resolve()
           and git(root,"branch","--show-current")==ref
           and git(root,"rev-parse","HEAD")==sha, "Tree or SHA mismatch")


def archive(root, tree, key, sha, apply):
    ref = "dev/"+key.lower()
    require_tree(tree, ref, sha)
    clean(tree, True)
    git(root,"merge-base","--is-ancestor",sha,"HEAD")
    ensure(not git(tree,"stash","list","--format=%gs").count(ref), "Check stash first")
    dest = tree.parent/"archives"/(key+"-"+sha+".bundle")
    print("Retain branch and verified bundle",dest)
    if apply:
        dest.parent.mkdir(exist_ok=True)
        ensure(not dest.exists(), "Existing archive, inspect first")
        git(root,"bundle","create",str(dest),"refs/heads/"+ref)
        git(root,"bundle","verify",str(dest))
        ensure(git(root,"bundle","list-heads",str(dest)).split()==[sha,"refs/heads/"+ref], "Wrong archive")
        require_tree(tree,ref,sha)
        clean(tree,True)
        git(root,"worktree","remove",str(tree))


def trial(root, parent, start, sha, validate):
    tmp = parent/("trial-"+uuid.uuid4().hex)
    git(root,"worktree","add","--detach",str(tmp),start)
    try:
        git(tmp,"merge","--no-ff","--no-commit",sha)
        ensure(git(tmp,"rev-parse","MERGE_HEAD")==sha, "Missing candidate")
        validate(tmp)
        git(tmp,"diff","--cached","--check")
        git(tmp,"commit","-qm","Accept offline task "+sha[:12])
        tip = git(tmp,"rev-parse","HEAD")
        ensure(git(tmp,"show","-s","--format=%P",tip)==start+" "+sha, "Unexpected parents")
        clean(tmp)
        return tip
    finally:
        merge = Path(git(tmp,"rev-parse","--path-format=absolute","--git-path","MERGE_HEAD"))
        if merge.exists():
            git(tmp,"merge","--abort")
        if not git(tmp,"status","--porcelain","--ignored"):
            git(root,"worktree","remove",str(tmp))
        else:
            print("Preserved trial with extra files",tmp)


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("action",choices=["plan","merge","archive"])
    parser.add_argument("task")
    parser.add_argument("--sha")
    parser.add_argument("--apply",action="store_true")
    args=parser.parse_args()
    root=m.R
    key=args.task
    tasks=m.load()
    reg,roles=scopes.policy(root)
    branch=git(root,"branch","--show-current")
    name=branch.removeprefix("integration/")
    scopes.authorize(reg,roles,name,branch,args.action,key)
    rules,orders=gov.policy(root,reg,tasks)
    gov.gate(rules,orders,name,key,args.action)
    if args.action in ("merge","archive"):
        gov.current(m.git,name)
    task=tasks[key]
    parent=scopes.tree_dir(root,m.git)
    ensure(re.fullmatch("[a-z][a-z0-9-]*",task["lane"]), "Invalid lane")
    tree=parent/task["lane"]
    ref="dev/"+key.lower()
    sha=git(root,"rev-parse","--verify",ref)
    start=git(root,"rev-parse","HEAD")
    if args.action!="plan":
        ensure(args.sha==sha,"Specify exact reviewed --sha")
        clean(root)
    if args.action=="archive":
        ensure(task["state"]=="DONE","Only DONE may retire")
        return archive(root,tree,key,sha,args.apply)
    cfg=json.loads(m.read("management/regression.json"))
    changed=git(root,"diff","--no-renames","--name-only","-z",start+"..."+sha).strip("\0").split("\0")
    suites=plan(cfg,key,tasks,changed)
    print(key,sha,"suites",*suites,flush=True)
    if args.action=="plan":
        return
    ensure(task["state"]=="REVIEW","Sync reviewed handoff first")
    require_tree(tree,ref,sha)
    clean(tree)
    subprocess.run([sys.executable,"-B","scripts/manage.py","accept",key,"--sha",sha],cwd=root,check=True)
    card="tasks/"+key+".md"
    hand="progress/handoffs/"+key+".md"
    prefixes=("tests/"+key+"/","reports/"+key+"/")
    ensure(all(p in (card,hand) or p.startswith(prefixes) for p in changed),"Outside test-only scope")
    ensure(any(p.startswith(prefixes[0]) for p in changed) and any(p.startswith(prefixes[1]) for p in changed)
           and hand in changed,"Missing evidence")
    for entry in git(root,"ls-tree","-r",sha,"--",card,hand,*prefixes).splitlines():
        ensure(entry.startswith("100644 "), "Unexpected file mode")
    test(tree,key)
    clean(tree)

    def validate(tmp):
        if key == "TASK-121":
            ensure(all(tasks[f"TASK-{i}"]["state"] == "DONE" for i in range(115,121)),
                   "Records gate needs accepted TASK-115 through TASK-120")
            subprocess.run([sys.executable,"-B","tests/TASK-121/gate.py","--root",str(tmp)],
                           cwd=tmp, check=True, timeout=900)
        for suite in suites:
            test(tmp,suite)
        git(tmp,"diff","--exit-code")
        path=tmp/card
        lines=path.read_text(encoding="utf-8-sig").splitlines()
        ensure(lines[2]=="状态 REVIEW" and lines[3:7]==m.read(card).splitlines()[3:7],"Card metadata changed")
        lines[2]="状态 DONE"
        path.write_text("\n".join(lines)+"\n",encoding="utf8",newline="\n")
        with (tmp/hand).open("a",encoding="utf8",newline="\n") as out:
            out.write("\n## 离线验收\n\n"+sha+" 通过 "+"、".join(suites)+"。未执行实机或真实推理。\n")
        subprocess.run([sys.executable,"-B","scripts/manage.py","check"],cwd=tmp,check=True)
        # Render the index from the candidate, never from a sibling's active tree.
        path,body=m.index(m.load(tmp),reg,name)
        rel=path.relative_to(root)
        (tmp/rel).write_text(body,encoding="utf8",newline="\n")
        git(tmp,"add","--",card,hand,str(rel))
        subprocess.run([sys.executable,"-B","scripts/manage.py","verify"],cwd=tmp,check=True)

    tip=trial(root,parent,start,sha,validate)
    require_tree(root,branch,start)
    require_tree(tree,ref,sha)
    clean(root)
    clean(tree)
    git(root,"merge","--ff-only",tip)
    print("Accepted",key,tip,"previous",start)


if __name__=="__main__":
    try:
        main()
    except (ValueError,subprocess.SubprocessError,KeyError) as exc:
        raise SystemExit(str(exc))
