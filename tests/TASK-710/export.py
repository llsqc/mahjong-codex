"""Export the reviewed Unified build subset from local Git. No checkout or Git writes."""
import argparse
from hashlib import sha256
import os
from pathlib import Path
import posixpath
import re
import subprocess

SOURCE = "e1a1b9cedb3e7785a03ee2c1296f14553441efe6"
parser = argparse.ArgumentParser()
parser.add_argument("--commit", required=True, choices=[SOURCE])
parser.add_argument("--out", required=True, type=Path)
args = parser.parse_args()
if os.path.lexists(args.out) or not args.out.parent.is_dir():
    parser.error("choose an unused directory name under an existing parent")

names = set("""
.gitignore .gitattributes build.cmd LICENSE NOTICE PRIVACY.md RELEASE.md THIRD_PARTY_NOTICES.md
README.md docs/usage.md docs/images/review.png CHANGELOG.md CONTRIBUTING.md
.github/ISSUE_TEMPLATE/bug_report.md .github/ISSUE_TEMPLATE/feature_request.md .github/PULL_REQUEST_TEMPLATE.md
scripts/export_demo_v1.py reports/TASK-121/demo-v1-hashes.json
tests/TASK-115/schema.py tests/TASK-119/record_io.py tests/TASK-120/notes.py
dotnet/global.json dotnet/Directory.Build.props dotnet/Directory.Packages.props
dotnet/tests/App.Tests/App.Tests.csproj dotnet/tests/App.Tests/packages.lock.json
dotnet/src/Parity/Parity.csproj dotnet/src/Parity/packages.lock.json
""".split())
names.update(f"tests/TASK-117/matches/demo-{n:02}.json" for n in range(1, 21))
names.update("migration/package/" + n for n in """
Bootstrap.ps1 Build.md Build.ps1 CheckBinaries.ps1 Portable.targets Prepare.ps1 Task228.targets
Unified.txt UnifiedManifest.ps1 UnifiedVersion.ps1 Verify.ps1 dependencies.json runtime-10.0.16.sha256
""".split())
names.update("src/" + n + ".py" for n in """
codex_client/client codex_client/probe decision/facts domain/core domain/decision domain/state
mahjong/actions/eligibility mahjong/scoring/shapes mahjong/scoring/yaku state/memory/strategy
""".split())
names.update("src/" + n + "/__init__.py" for n in """
akagi decision decision/endgame decision/observer decision/offline decision/unified decision/verify
domain mahjong/actions mahjong/cache mahjong/defense mahjong/rank mahjong/risk mahjong/scoring
mahjong/shanten mahjong/ukeire metrics replay replay/reviewlog rules/match state/memory web/state
""".split())
modules = "Akagi App Codex Decision Desktop Domain GameState Replay Scoring Strategy Tiles Vision WebFlow WebMatch WebStream"
roots = tuple("dotnet/src/" + n + "/" for n in modules.split())
excluded = {"ArchiveMenu.cs", "SetupMenu.cs", "PracticeShell.cs", "Program.cs"}


def git(*command, **kwargs):
    return subprocess.check_output(["git", "--no-replace-objects", *command], **kwargs)


objects = {}
for row in git("ls-tree", "-rz", args.commit).split(b"\0"):
    if not row:
        continue
    meta, path = row.split(b"\t", 1)
    name = path.decode()
    if name.startswith(roots) and name.endswith((".cs", ".csproj", ".xaml", "/packages.lock.json")):
        names.add(name)
    if name.startswith("tools/Practice/") and name.endswith(".cs") and Path(name).name not in excluded:
        names.add(name)
    if name in names:
        mode, kind, oid = meta.split()
        if mode != b"100644" or kind != b"blob":
            raise ValueError("regular files only")
        objects[name] = oid
if names != objects.keys():
    raise ValueError("missing build inputs")

stream = git("cat-file", "--batch", input=b"".join(oid + b"\n" for oid in objects.values()))
files = {}
pos = 0
for name, oid in objects.items():
    end = stream.index(b"\n", pos)
    found, kind, size = stream[pos:end].split()
    if found != oid or kind != b"blob":
        raise ValueError("invalid Git object")
    files[name] = stream[end + 1:end + 1 + int(size)]
    pos = end + 2 + int(size)

files[".gitignore"] += b"\n!/docs/images/review.png\n"
readme = files["README.md"].decode()
files["README.md"] = re.sub(r"^- \[架构\].+?\[发行检查\]", "- [发行检查]", readme, flags=re.M).encode()
files["CONTRIBUTING.md"] = files["CONTRIBUTING.md"].decode().replace(
    "、[仓库规则](AGENTS.md)和[工作流](docs/05-workflow.md)", "").encode()
links = 0
for name, data in files.items():
    if not name.endswith(".md"):
        continue
    for dest in re.findall(r"\[[^\]]*\]\(([^)]+)\)", data.decode()):
        if dest.startswith("https://"):
            continue
        rel, _, anchor = dest.partition("#")
        target = posixpath.normpath(posixpath.join(posixpath.dirname(name), rel))
        if target not in files or (anchor and not re.search(
                r"^#+ " + re.escape(anchor) + "$", files[target].decode(), re.M)):
            raise ValueError("missing relative link or anchor")
        links += 1
if sha256(files["docs/images/review.png"]).hexdigest() != "80fd6a7378117f0dbba29d52118c7185ef5996d485eee53d90980fd907a4dd56":
    raise ValueError("unexpected image")
args.out.mkdir()
for name, data in files.items():
    dest = args.out / name
    dest.parent.mkdir(parents=True, exist_ok=True)
    with dest.open("xb") as output:
        output.write(data)
print(f"Exported {len(files)} files, checked {links} relative references. No Git metadata.")
