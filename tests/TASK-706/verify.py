"""Independently verify TASK-706 outputs using only the Python standard library."""
import hashlib
import json
from pathlib import Path
import sys
import zipfile


def digest(data):
    return hashlib.sha256(data).hexdigest().upper()


def verify(path):
    folder = path.with_suffix("")
    checksum = path.with_suffix(".zip.sha256").read_text().strip()
    if checksum != f"{digest(path.read_bytes())}  {path.name}":
        raise ValueError("ZIP hash")
    manifest = folder / "SHA256SUMS.txt"
    expected = {name: h for h, name in (s.split("  ", 1) for s in manifest.read_text().splitlines())}
    expected[manifest.name] = digest(manifest.read_bytes())
    demos = json.loads(Path("reports/TASK-121/demo-v1-hashes.json").read_bytes())
    for name, h in demos.items():
        if expected["demo-v1/" + name] != h.upper():
            raise ValueError(name)
    if len(expected) != 526 or len(demos) != 20 or len(manifest.read_text().splitlines()) != 525:
        raise ValueError("inventory")
    if set(expected) != {p.relative_to(folder).as_posix() for p in folder.rglob("*") if p.is_file()}:
        raise ValueError("inventory")
    # Ignore upstream runtime strings, whose files are pinned separately.
    markers = ["TASK706_PRIVATE_SENTINEL", str(path.resolve().parents[1]), ".worktrees\\"]
    with zipfile.ZipFile(path) as archive:
        names = sorted(folder.name + "/" + n for n in expected)
        if names != sorted(archive.namelist()):
            raise ValueError("unexpected ZIP names")
        for name, h in expected.items():
            data = archive.read(folder.name + "/" + name)
            if data != (folder / name).read_bytes() or digest(data) != h:
                raise ValueError(name)
            if not name.startswith("runtime/"):
                for marker in markers:
                    if any(marker.encode(enc) in data for enc in ("utf8", "utf-16le")):
                        raise ValueError("local data in " + name)
    print("PASS", checksum)


if __name__ == "__main__":
    outputs = sorted(Path(sys.argv[1]).glob("*.zip"))
    if not outputs:
        raise ValueError("missing output")
    for output in outputs:
        verify(output)
