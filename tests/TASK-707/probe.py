"""Exercise the current Unified verifier on disposable copies of a synthetic build."""
from hashlib import sha256
from pathlib import Path
from subprocess import run
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile


def digest(data):
    return sha256(data).hexdigest().upper()


def probe(folder, out, expected="", trusted=None):
    args = ["pwsh", "-NoProfile", "-File", "migration/package/Verify.ps1",
            "-Folder", str(folder), "-Extract", str(out)]
    if trusted:
        args += ["-TrustedZipHash", trusted]
    result = run(args, capture_output=True)
    log = (result.stdout + result.stderr).decode("utf8", "replace")
    if bool(result.returncode) != bool(expected) or expected not in log:
        raise ValueError(log)
    print("PASS", out.name, expected or "trusted ZIP")


def fixture(work, files, archive):
    folder = work / "Test"
    for name, data in files.items():
        path = folder / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
    package = work / "Test.zip"
    with ZipFile(package, "w") as z:
        for name, data in archive.items():
            z.writestr("Test/" + name, data)
    checksum = digest(package.read_bytes())
    (work / "Test.zip.sha256").write_text(checksum + "  Test.zip\n", encoding="ascii")
    return folder


def test(package):
    trusted = digest(package.read_bytes())
    with TemporaryDirectory(dir="scratch") as tmp:
        probe(package.with_suffix(""), Path(tmp) / "baseline", trusted=trusted)
    with ZipFile(package) as z:
        source = {n.split("/", 1)[1]: z.read(n) for n in z.namelist()}
    for target in ["PRIVACY.md", "runtime/LICENSE.txt", "demo-v1/demo-01.json", "MahjongCodex.App.dll"]:
        files = source.copy()
        files[target] += b"tamper"
        files["SHA256SUMS.txt"] = files["SHA256SUMS.txt"].replace(
            digest(source[target]).encode(), digest(files[target]).encode())
        with TemporaryDirectory(dir="scratch") as tmp:
            folder = fixture(Path(tmp), files, files)
            if target.endswith(".dll"):
                probe(folder, Path(tmp) / target, "ZIP SHA256 mismatch", trusted)
            else:
                probe(folder, Path(tmp) / Path(target).name, "Manifest mismatch")
    for mode, reason in [("missing-folder", "Unexpected file count"),
                         ("missing-zip", "Incomplete ZIP"),
                         ("extra-folder", "Hash mismatch"),
                         ("extra-zip", "Unexpected ZIP entry"),
                         ("zip-content", "Hash mismatch")]:
        altered = source.copy()
        if mode.startswith("missing"):
            del altered["NOTICE"]
        elif mode.startswith("extra"):
            altered["Rollback.ps1"] = b"unexpected"
        else:
            altered["README.txt"] += b"tamper"
        with TemporaryDirectory(dir="scratch") as tmp:
            folder = fixture(Path(tmp), altered, source) if mode.endswith("folder") else fixture(Path(tmp), source, altered)
            probe(folder, Path(tmp) / mode, reason)


if __name__ == "__main__":
    test(Path(sys.argv[1]))
