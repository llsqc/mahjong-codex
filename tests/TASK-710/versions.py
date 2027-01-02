"""Run from the fixed commit's clean clone with the candidate ZIP argument."""
import importlib.util
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile

spec = importlib.util.spec_from_file_location("checks", "tests/TASK-707/probe.py")
checks = importlib.util.module_from_spec(spec)
spec.loader.exec_module(checks)
with ZipFile(sys.argv[1]) as z:
    source = {k.split("/", 1)[1]: z.read(k) for k in z.namelist()}
exe = "MahjongCodex.exe"
app = "MahjongCodex.App.dll"
old = source[app]


def change(before, after):
    assert len(before) == len(after) and before in old
    return old.replace(before, after, 1)


for label, name, data, reason in [
    ("product", app, change("v0.1.0-rc.1+".encode("utf-16le"), "v0.1.0-rc.2+".encode("utf-16le")), "version mismatch"),
    ("commit", app, change("e1a1b9cedb3e7785a03ee2c1296f14553441efe6".encode("utf-16le"),
                           ("b" * 40).encode("utf-16le")), "version mismatch"),
    ("number", app, change(bytes.fromhex("bd04effe000001000100000001000000"),
                           bytes.fromhex("bd04effe000001000100000002000000")), "version mismatch"),
    ("host", exe, old, "apphost mismatch"),
    ("assembly", app, source["MahjongCodex.Akagi.dll"], "assembly mismatch"),
    ("name", app, old, "package name mismatch"),
]:
    files = source.copy()
    files[name] = data
    files["SHA256SUMS.txt"] = files["SHA256SUMS.txt"].replace(
        checks.digest(source[name]).encode(), checks.digest(data).encode())
    with TemporaryDirectory(dir="scratch") as tmp:
        folder = checks.fixture(Path(tmp), files, files)
        checks.probe(folder, Path(tmp) / label, reason)
