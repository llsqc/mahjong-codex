"""Local workflow checks. No service calls or automatic session creation."""
import json
import re

if __package__:
    from . import scopes
else:
    import scopes


def ensure(condition, message):
    if not condition:
        raise ValueError(message)


def unique(items):
    obj = {}
    for key, value in items:
        ensure(key not in obj, "重复登记 " + key)
        obj[key] = value
    return obj


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)


def covers(prefix, path):
    return path == prefix or (prefix.endswith("/") and path.startswith(prefix))


def policy(root, registry, tasks):
    rules = read(root / "management/workflow.json")
    routes = rules["dispatch"]
    ensure(isinstance(routes, list) and len(set(routes)) == len(routes)
           and all(r in registry and registry[r].get("enabled", True) for r in routes), "无效派单路线")
    ensure(isinstance(rules["frozen"], dict), "缺冻结表")
    for key, reason in rules["frozen"].items():
        ensure(key in tasks and isinstance(reason, str) and reason.strip(), "无效冻结记录 " + key)
    orders = {}
    reserved = {}
    for path in sorted((root / "management/orders").glob("*.json")):
        key = path.stem
        ensure(key in tasks and not path.is_symlink(), "未知委托 " + key)
        order = orders[key] = read(path)
        name = scopes.owner(registry, key)
        ensure(order["route"] == name and order["goal"].strip(), "委托归属或目标错误 " + key)
        checks = order["reviews"]
        ensure(isinstance(checks, list) and len(checks) == len(set(checks))
               and all(r in registry and r != name for r in checks), "无效独立复核 " + key)
        ensure(type(order["ui"]) is bool and (not order["ui"] or "visual" in checks),
               "界面变更须视觉复核 " + key)
        ensure(isinstance(order["paths"], list), "缺写入清单 " + key)
        for item in order["paths"]:
            ensure(isinstance(item, str) and item, "无效委托路径 " + key)
            probe = item + "file" if item.endswith("/") else item
            ensure(scopes.allowed(registry, name, key, probe), "委托越界 " + item)
            if probe.startswith(("dotnet/src/App/UI/", "dotnet/src/Desktop/", "dotnet/src/App/Runtime/Presentation/")):
                ensure(order["ui"], "界面路径必须声明 ui")
            if tasks[key]["state"] != "DONE":
                p = item.casefold()
                for other, owner in reserved.items():
                    ensure(owner == key or not (covers(other, p) or covers(p, other)),
                           "并行写入冲突 " + owner + " " + key)
                reserved[p] = key
    return rules, orders


def current(git, name):
    # Compare the committed policy as well as local edits. A stale route must not dispatch.
    paths = ("management/workflow.json", "management/permissions.json", "management/scopes.json",
             "scripts/manage.py", "scripts/scopes.py", "scripts/governance.py", "scripts/integrate.py")
    ensure(not git("diff", "--name-only", "refs/heads/integration/control", "--", *paths),
           "请先同步总控治理版本 " + name)


def block(rules, name, key=None):
    if key in rules["frozen"]:
        return "冻结 " + rules["frozen"][key]
    if name not in rules["dispatch"]:
        return "路线暂停派单 " + name
    return ""


def gate(rules, orders, name, key, action):
    if action not in ("assign", "open", "accept", "merge", "archive", "bind"):
        return
    reason = block(rules, name, key)
    ensure(not reason, reason)
    if key and action != "archive":
        ensure(key in orders and orders[key]["route"] == name, "缺本路线委托 " + key)


def check_paths(registry, name, key, order, paths):
    card = "tasks/" + key + ".md"
    hand = "progress/handoffs/" + key + ".md"
    prefixes = ("tests/" + key + "/", "reports/" + key + "/")
    ensure(hand in paths and card in paths and any(p.startswith(prefixes[1]) for p in paths),
           "缺任务卡、交接或报告")
    for path in paths:
        ensure(scopes.allowed(registry, name, key, path) and
               (path in (card, hand) or path.startswith(prefixes)
                or any(covers(item, path) for item in order["paths"])), "越界 " + path)
        if path.startswith(("dotnet/src/App/UI/", "dotnet/src/Desktop/", "dotnet/src/App/Runtime/Presentation/")):
            ensure(order["ui"], "界面路径必须声明 ui")


def evidence(git, key, sha, name, order):
    """Read committed decisions from the owning branches, never from the developer."""
    for reviewer in [name, *order["reviews"]]:
        ref = "refs/heads/integration/" + reviewer
        prefix = "management/reviews/" + reviewer + "/" + key + "/"
        record = json.loads(git("show", ref + ":" + prefix + sha + ".json"), object_pairs_hook=unique)
        ensure(record["task"] == key and record["sha"] == sha and record["reviewer"] == reviewer
               and record["result"] == "PASS" and record["checks"].strip()
               and record["untested"].strip(), "复核不通过或版本不符 " + reviewer)
        report = record["report"]
        ensure(report == prefix + sha + ".md"
               and git("show", ref + ":" + report).strip(), "缺复验报告 " + reviewer)


def handover(git):
    """List every existing tree, including unmanaged ones. No fetch or mutation."""
    issues = []
    for entry in git("worktree", "list", "--porcelain").split("\n\n"):
        fields = dict(line.split(" ", 1) for line in entry.splitlines() if " " in line)
        root = fields["worktree"]
        ref = fields.get("branch", "").removeprefix("refs/heads/")
        head = fields.get("HEAD", "-")
        dirty = bool(git("-C", root, "status", "--porcelain", "-uall"))
        remote = "refs/remotes/origin/" + ref
        counts = "missing"
        if ref and git("for-each-ref", "--format=%(refname)", remote) == remote:
            counts = git("rev-list", "--left-right", "--count", remote + "..." + head).split()
        print(root, ref or "detached", head, "dirty" if dirty else "clean",
              "remote/local", "/".join(counts) if isinstance(counts, list) else counts)
        if dirty or counts != ["0", "0"]:
            issues.append(ref or root)
    ensure(not issues, "换机前需核对 " + ", ".join(issues))


def slots(trees, registry, tasks, git, load):
    """Read route ledgers when present. The global index can lag a route."""
    rows = {}
    for name, spec in registry.items():
        root = trees / name
        present = (root / ".git").is_file()
        if present:
            ensure(git("-C", str(root), "branch", "--show-current") == "integration/" + name,
                   "路线工作树分支不符 " + name)
        state = ("available" if present else "missing") if spec.get("enabled", True) else "disabled"
        rows[name] = ("-" if name == "control" else "control", name, state)
        if state == "disabled":
            continue
        for key, task in (load(root) if present else tasks).items():
            if scopes.owner(registry, key) != name or task["state"] in ("TODO", "DONE"):
                continue
            lane = task["lane"]
            ensure(lane not in {v[1] for v in rows.values()} and lane not in registry, "工作树重复 " + lane)
            rows[key] = (name, lane, task["state"])
    return rows


def sessions(trees, registry, tasks, rules, git, load, action, slot, token):
    rows = slots(trees, registry, tasks, git, load)
    # One machine-local file shared by all worktrees. Only control writes it.
    path = trees.parent / "scratch/session-bindings.json"
    bindings = read(path) if path.exists() else {}
    if action == "sessions":
        for key, (parent, lane, state) in rows.items():
            print(key, "parent=" + parent, "lane=" + lane, state,
                  "bound" if key in bindings else "unbound",
                  "FROZEN" if key in rules["frozen"] else "")
        for key in bindings.keys() - rows.keys():
            print(key, "stale")
        return
    ensure(git("branch", "--show-current") == "integration/control", "仅总控登记本机绑定")
    ensure((trees / "control" / ".git").is_file(), "缺总控树")
    ensure(token and re.fullmatch("[a-zA-Z0-9_-]{1,96}", token), "需要本机会话代号")
    original = bindings.copy()
    if action == "unbind":
        ensure(bindings.get(slot) == token, "原绑定不符")
        ensure(not any(p == slot and k in bindings for k, (p, _, _) in rows.items()), "请先解绑下级")
        del bindings[slot]
    else:
        ensure(slot in rows and slot not in bindings and token not in bindings.values(), "未知或重复绑定")
        parent, lane, state = rows[slot]
        ensure(state in ("available", "ASSIGNED", "ACTIVE", "REVIEW"), "不可绑定 " + state)
        if slot != "control":
            current(git, slot)
        ensure(parent == "-" or parent in bindings, "上级未绑定")
        if slot not in registry:
            _, local = policy(trees / parent, registry, load(trees / parent))
            gate(rules, local, parent, slot, "bind")
            ensure(git("-C", str(trees / lane), "branch", "--show-current") == "dev/" + slot.lower(),
                   "任务工作树不符")
        bindings[slot] = token
    path.parent.mkdir(exist_ok=True)
    tmp = path.with_suffix(".tmp")
    with tmp.open("x", encoding="utf8") as out:
        # Recheck under exclusive creation in case a second operator just bound a slot.
        latest = read(path) if path.exists() else {}
        if latest == original:
            json.dump(bindings, out, indent=2)
    if latest != original:
        tmp.unlink()
        raise ValueError("绑定记录已变化，请重新核对")
    tmp.replace(path)
    print(action, slot)
