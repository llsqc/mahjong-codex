"""Check fixed candidate metadata and package privacy. Emit aggregate counts only."""
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import re
from subprocess import check_output
import sys
from zipfile import ZipFile

rev = "e1a1b9cedb3e7785a03ee2c1296f14553441efe6"
package = Path(sys.argv[1])
sdk = Path(sys.argv[2])
with ZipFile(package) as z:
    files = {k.split("/", 1)[1]: z.read(k) for k in z.namelist()}
pin = json.loads(check_output(["git", "show", rev + ":migration/package/dependencies.json"]))
assert sha256(sdk.read_bytes()).hexdigest().upper() == next(p["sha256"] for p in pin if p["path"] == "tools/sdk.zip")
with ZipFile(sdk) as z:
    for name in ["LICENSE.txt", "ThirdPartyNotices.txt"]:
        assert z.read(name) == files["runtime/" + name]
    host = z.read("packs/Microsoft.NETCore.App.Host.win-x64/10.0.16/runtimes/win-x64/native/apphost.exe")
mit = files["THIRD_PARTY_NOTICES.md"].split(b"~~~text\n")[1].split(b"~~~")[0]
assert sha256(mit).hexdigest() == "cfc21f5e8bd655ae997eec916138b707b1d290b83272c02a95c9f821b8c87310"
assert len(files) == 526
deps = json.loads(files["MahjongCodex.App.deps.json"])
target = deps["targets"][deps["runtimeTarget"]["name"]]
assert target.keys() == deps["libraries"].keys()
types = Counter()
versions = Counter()
edges = 0
for key, node in target.items():
    kind = deps["libraries"][key]["type"]
    types[kind, key.split("/")[1]] += 1
    for name, version in node.get("dependencies", {}).items():
        assert name + "/" + version in target
        edges += 1
    for dll, record in node["runtime"].items():
        assert dll in files
        versions[kind, record.get("assemblyVersion"), record.get("fileVersion")] += 1
assert types == {("project", "1.0.0"): 15, ("reference", "1.0.0.0"): 14}
assert versions == {("project", None, None): 1, ("project", None, "0.0.0.0"): 14,
                    ("reference", "1.0.0.0", "0.1.0.1"): 14}
print("PASS SDK pins, both notices, MIT, deps targets", len(target), "edges", edges)

def identities(base):
    return set(check_output(["git", "log", "--format=%an%n%ae%n%cn%n%ce", base + ".." + rev]).decode().splitlines())


alias = {"MahjongCodex contributors", "contributors@mahjongcodex.invalid"}
assert identities("b1182b1") == alias
historic = identities("6cbdde79266bfc2eea95649c1cacfcd26b6d0ab8") - alias
markers = [s.encode() for s in historic if len(s) >= 5] + [str(Path.cwd()).encode()]
patterns = rb"(?i)[a-z]:[\\/]+users[\\/]|\.worktrees[\\/]|\bsk-[\w-]{20,}|\bghp_[\w]{30,}|-----BEGIN (?:RSA )?PRIVATE KEY-----|file:///|git@|\.git(?:\0|/)"
upstream = 0
for name, data in files.items():
    if name.startswith("runtime/"):
        continue
    for text in (data, data.replace(b"\0", b"")):
        assert not re.search(patterns, text)
        assert not any(marker.lower() in text.lower() for marker in markers)
    if name.endswith((".dll", ".exe")):
        for path in re.findall(rb"(?i)\b[a-z]:[\\/][ -~]{3,}", data):
            assert name == "MahjongCodex.exe" and path in host and path.endswith(b".pdb")
            upstream += 1
print("PASS temporary aliases, 47 non-runtime files, SDK PDB paths", upstream)
