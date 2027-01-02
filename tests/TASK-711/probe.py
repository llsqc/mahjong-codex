"""From the fixed source clone, check Lite rejection cases on synthetic copies."""
from pathlib import Path
import runpy
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile

checks = runpy.run_path("tests/TASK-707/probe.py")
digest, fixture, probe = (checks[key] for key in ("digest", "fixture", "probe"))
path, trusted = Path(sys.argv[1]), sys.argv[2]
with TemporaryDirectory(dir="scratch") as tmp:
    probe(path.with_suffix(""), Path(tmp) / "baseline", trusted=trusted)
with ZipFile(path) as z:
    source = {k.split("/", 1)[1]: z.read(k) for k in z.namelist()}


def change(label, target, before, after, reason):
    files = source.copy()
    data = files[target]
    assert before in data and len(before) == len(after)
    files[target] = data.replace(before, after, 1)
    files["SHA256SUMS.txt"] = files["SHA256SUMS.txt"].replace(
        digest(data).encode(), digest(files[target]).encode())
    with TemporaryDirectory(dir="scratch") as tmp:
        probe(fixture(Path(tmp), files, files), Path(tmp) / label, reason)


exe = "MahjongCodex.exe"
app = "MahjongCodex.App.dll"
change("private-host", exe, b"\x0c\0\0" + source[exe][151395:151904] + b"MahjongCodex.App.dll",
       b"\x03\0\0" + source[exe][151395:151904] + b"MahjongCodex.App.dll", "apphost mismatch")
change("entry", exe, b"MahjongCodex.App.dll\0", b"MahjongCodex.Xpp.dll\0", "apphost mismatch")
change("framework", "MahjongCodex.App.runtimeconfig.json", b"10.0.0", b"11.0.0", "framework mismatch")
for label, target, before, after, reason in [
    ("attribution", app, "2026–2027", "2026–2028", "attribution mismatch"),
    ("product", app, "v0.1.0-rc.1+", "v0.1.0-rc.2+", "version mismatch"),
]:
    change(label, target, before.encode("utf-16le"), after.encode("utf-16le"), reason)
change("notice", "ThirdPartyNotices.txt", b".NET Runtime", b".NET RunTime", "Manifest mismatch")
change("license", "LICENSE", b"Apache License", b"Apache LICEnse", "Manifest mismatch")
for label, reason in [("missing-dir", "Unexpected file count"), ("missing-zip", "Incomplete ZIP"),
                      ("extra-dir", "Hash mismatch"), ("extra-zip", "Unexpected ZIP entry"),
                      ("runtime", "Manifest mismatch"), ("name", "package name mismatch"),
                      ("digest", "ZIP SHA256 mismatch")]:
    changed = source.copy()
    if label.startswith("missing"):
        del changed["NOTICE"]
    if label.startswith("extra") or label == "runtime":
        changed["runtime/hostfxr.dll"] = b"synthetic"
    if label == "runtime":
        changed["SHA256SUMS.txt"] += (digest(b"synthetic") + "  runtime/hostfxr.dll\n").encode()
    with TemporaryDirectory(dir="scratch") as tmp:
        folder = fixture(Path(tmp), source if label.endswith("zip") else changed,
                         source if label.endswith("dir") else changed)
        probe(folder, Path(tmp) / label, reason, trusted if label == "digest" else None)
