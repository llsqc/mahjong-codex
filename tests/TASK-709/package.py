"""Check the isolated rebuild ZIP against the pinned Git inputs. Never print user data."""
import hashlib
import json
from pathlib import Path
import re
from subprocess import check_output
import sys
from zipfile import ZipFile

rev = "553544ef3a9d1cf105965696f650abd366ad02bf"


def original(path):
    return check_output(["git", "show", rev + ":" + path])


def digest(data):
    return hashlib.sha256(data).hexdigest().upper()


package = Path(sys.argv[1])
assert digest(package.read_bytes()) == sys.argv[2].upper()
with ZipFile(package) as z:
    paths = z.namelist()
    prefix = package.stem + "/"
    assert len(paths) == len(set(paths)) == 526 and all(p.startswith(prefix) for p in paths)
    files = {p[len(prefix):]: z.read(p) for p in paths}

for doc in ["LICENSE", "NOTICE", "THIRD_PARTY_NOTICES.md", "PRIVACY.md", "RELEASE.md"]:
    assert files[doc] == original(doc)
assert files["README.txt"] == original("migration/package/Unified.txt")
assert digest(files["LICENSE"]) == "CFC7749B96F63BD31C3C42B5C471BF756814053E847C10F3EB003417BC523D30"
pins = original("migration/package/runtime-10.0.16.sha256")
assert files["runtime-10.0.16.sha256"] == pins
runtime = {name: h for h, name in (s.split("  ", 1) for s in pins.decode().splitlines())}
demos = json.loads(original("reports/TASK-121/demo-v1-hashes.json"))
assert len(runtime) == 479 and len(demos) == 20
for name, h in runtime.items():
    assert digest(files["runtime/" + name]) == h
for name, h in demos.items():
    data = files["demo-v1/" + name]
    assert digest(data) == h.upper() and json.loads(data)
assert b"MICROSOFT .NET LIBRARY" in files["runtime/LICENSE.txt"]
assert b".NET Runtime" in files["runtime/ThirdPartyNotices.txt"]
apps = [p for p in files if "/" not in p and p.endswith((".dll", ".exe"))]
assert len(apps) == 16 and [p for p in apps if p.endswith(".exe")] == ["MahjongCodex.exe"]
assert all(files[p][:2] == b"MZ" for p in apps)
private = re.compile(rb"(?i)[a-z]:[\\/]+users[\\/]|\.worktrees[\\/]|\bsk-[\w-]{20,}|\bghp_[\w]{30,}|-----BEGIN (?:RSA )?PRIVATE KEY-----")
for name, data in files.items():
    if not name.startswith("runtime/"):
        assert not private.search(data) and not private.search(data.replace(b"\0", b""))
print("PASS 526 files, 6 documents, 479 runtime, 20 demos, 16 root PE, 47 non-runtime marker scans")
