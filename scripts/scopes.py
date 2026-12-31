"""Local routing policy. Git branch permissions are workflow checks, not an OS ACL."""
import json
import re
from pathlib import Path, PurePosixPath


def validate(scopes, roles):
    if "control" not in scopes:
        raise ValueError("missing control")
    used, paths = set(), []
    for name, spec in scopes.items():
        if not re.fullmatch(r"[a-z][a-z0-9-]*", name):
            raise ValueError("invalid scope")
        role = "controller" if name == "control" else "subcontroller"
        if not isinstance(spec.get("enabled", True), bool):
            raise ValueError("invalid enabled flag")
        if spec["role"] != role or role not in roles or not spec["ranges"]:
            raise ValueError("invalid role or empty range")
        for a, b in spec["ranges"]:
            if not 1 <= a <= b <= 999 or used.intersection(range(a, b+1)):
                raise ValueError("invalid or overlapping number range")
            used.update(range(a, b+1))
        for prefix in spec["paths"]:
            p = PurePosixPath(prefix)
            if (not p.parts or p.is_absolute() or ".." in p.parts or ":" in prefix
                    or p.as_posix()+"/" != prefix or "\\" in prefix
                    or p.parts[0].lower() in {"tasks","management","scripts","progress",".git",".worktrees"}):
                raise ValueError("invalid directory")
            lower = prefix.lower()
            if any(lower.startswith(x) or x.startswith(lower) for x in paths):
                raise ValueError("overlapping directory")
            paths.append(lower)


def policy(root):
    def read(name):
        return json.loads((root/"management"/(name+".json")).read_text(encoding="utf8"))
    scopes, roles = read("scopes"), read("permissions")
    validate(scopes, roles)
    return scopes, roles


def owner(scopes, key):
    n = int(key.removeprefix("TASK-"))
    for name, spec in scopes.items():
        if any(a <= n <= b for a,b in spec["ranges"]):
            return name
    raise ValueError("unassigned number: "+key)


def authorize(scopes, roles, name, branch, action, key=None):
    if name not in scopes or branch != "integration/"+name:
        raise ValueError("wrong integration branch")
    if not scopes[name].get("enabled", True):
        raise ValueError("disabled route")
    if action not in roles[scopes[name]["role"]] or (key and owner(scopes,key)!=name):
        raise ValueError("out of scope")


def allowed(scopes, name, key, path):
    if not path or "\\" in path or ":" in path or any(
            part in ("", ".", "..") or part.endswith((" ", ".")) or part.lower() == ".git"
            for part in path.split("/")):
        return False
    if owner(scopes,key) != name:
        return False
    if path in {f"tasks/{key}.md", f"progress/handoffs/{key}.md"}:
        return True
    if path.startswith((f"tests/{key}/",f"reports/{key}/")):
        return True
    if "TASK-105" <= key <= "TASK-125":
        return False
    spec = scopes[name]
    if path in spec.get("exceptions",{}).get(key,[]):
        return True
    if name == "control":
        return (not path.lower().startswith((".agents/",".codex/","tests/management/","docs/","prompts/","dotnet/","migration/","tasks/","tests/task-","reports/task-","progress/","management/","scripts/","docs/migration/"))
                and path.lower() not in {"agents.md", "home.md", ".gitignore", ".gitattributes"}
                and not any(path.lower().startswith(p.lower()) for v in scopes.values() for p in v["paths"]))
    return path.startswith(tuple(spec["paths"]))


def tree_dir(root, git):
    if (root/".git").is_file():
        return Path(git("rev-parse","--path-format=absolute","--git-common-dir")).parent/".worktrees"
    return root/".worktrees"
