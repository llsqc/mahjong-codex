"""Check original Lite build files against the fixed Git source and pinned SDK."""
from hashlib import sha256
import json
from pathlib import Path
import re
from subprocess import check_output
import sys
from zipfile import ZipFile


def git(*args):
    return check_output(["git", *args])


rev = "36de4b93cfbb1a1e616274c2f2b2ee9cb6800dec"
package, sdk = map(Path, sys.argv[1:])
folder = package.with_suffix("")
assert folder.name.startswith("MahjongCodex-Lite-v0.1.0-rc.1-local3-")
with ZipFile(package) as z:
    paths = [folder.name + "/" + p.relative_to(folder).as_posix() for p in folder.rglob("*") if p.is_file()]
    assert len(paths) == 47 and sorted(z.namelist()) == sorted(paths)
    files = {name.split("/", 1)[1]: z.read(name) for name in paths}
for key, data in files.items():
    assert data == (folder / key).read_bytes()
    assert not key.lower().startswith("runtime")
for name in ("LICENSE", "NOTICE", "THIRD_PARTY_NOTICES.md", "PRIVACY.md", "RELEASE.md"):
    assert files[name] == git("show", rev + ":" + name)
assert files["README.txt"] == git("show", rev + ":migration/package/Unified.txt")
assert b"MahjongCodex contributors" in files["NOTICE"]
assert sha256(files["LICENSE"]).hexdigest() == "cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30"
mit = files["THIRD_PARTY_NOTICES.md"].split(b"~~~text\n")[1].split(b"~~~")[0]
assert sha256(mit).hexdigest() == "cfc21f5e8bd655ae997eec916138b707b1d290b83272c02a95c9f821b8c87310"
pin = json.loads(git("show", rev + ":migration/package/dependencies.json"))
assert sha256(sdk.read_bytes()).hexdigest().upper() == next(p["sha256"] for p in pin if p["path"] == "tools/sdk.zip")
with ZipFile(sdk) as z:
    assert z.read("ThirdPartyNotices.txt") == files["ThirdPartyNotices.txt"]
    host = z.read("packs/Microsoft.NETCore.App.Host.win-x64/10.0.16/runtimes/win-x64/native/apphost.exe")
    assert host == z.read("sdk/10.0.405/AppHostTemplate/apphost.exe")
assert sha256(host).hexdigest() == "ae8f9f4deaf8ccbcac32d7513062d3847d14a7b46cbd883bd2edd6afa5d49796"
exe = files["MahjongCodex.exe"]
assert exe[151392:151395] == bytes((12, 0, 0))
assert exe[151904:151925] == b"MahjongCodex.App.dll\0"
frameworks = json.loads(files["MahjongCodex.App.runtimeconfig.json"])["runtimeOptions"]["frameworks"]
assert {f["name"]: f["version"] for f in frameworks} == {
    "Microsoft.NETCore.App": "10.0.0", "Microsoft.WindowsDesktop.App": "10.0.0"}
demos = json.loads(git("show", rev + ":reports/TASK-121/demo-v1-hashes.json"))
assert len(demos) == 20
for name, digest in demos.items():
    assert sha256(files["demo-v1/" + name]).hexdigest() == digest

aliases = {"MahjongCodex contributors", "contributors@mahjongcodex.invalid"}
authors = lambda base: set(git("log", "--format=%an%n%ae%n%cn%n%ce", base + ".." + rev).decode().splitlines())
assert authors("b183553") == aliases
markers = [s.encode() for s in authors("6cbdde7") - aliases if len(s) >= 5] + [str(Path.cwd()).encode()]
patterns = rb"(?i)[a-z]:[\\/]+users[\\/]|\.worktrees[\\/]|\bsk-[\w-]{20,}|\bghp_[\w]{30,}|-----BEGIN (?:RSA )?PRIVATE KEY-----|file:///|git@|\.git(?:\0|/)"
upstream = 0
for name, data in files.items():
    for text in (data, data.replace(b"\0", b"")):
        assert not any(marker.lower() in text.lower() for marker in markers)
        if name != "ThirdPartyNotices.txt":
            assert not re.search(patterns, text)
    if name.endswith((".dll", ".exe")):
        for path in re.findall(rb"(?i)\b[a-z]:[\\/][ -~]{3,}", data):
            assert name == "MahjongCodex.exe" and path in host and path.endswith(b".pdb")
            upstream += 1
print("PASS 47 entries, 20 demos, SDK + notices, Apache + MIT, host, frameworks, identity, SDK PDB paths", upstream)
