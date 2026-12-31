"""Build with the selected Windows x64 Python from any working directory."""
import os
from pathlib import Path
import subprocess
import sys
import sysconfig
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[2]
NAME = "MahjongCodexPreview"


def optional_modules(root):
    for name in ("manual", "settings"):
        path = root / "src" / name
        if path.with_suffix(".py").is_file() or (path / "__init__.py").is_file():
            yield "src." + name


def build():
    if sys.platform != "win32" or sysconfig.get_platform() != "win-amd64":
        raise SystemExit("Requires Windows x64 Python")
    scratch = ROOT / "scratch"
    scratch.mkdir(exist_ok=True)
    with TemporaryDirectory(dir=scratch) as tmp:
        env = dict(os.environ, PYINSTALLER_CONFIG_DIR=tmp, PYTHONDONTWRITEBYTECODE="1")
        env.pop("PYTHONPATH", None)
        args = [sys.executable, "-I", "-B", "-m", "PyInstaller", "--onedir",
                "--console", "--noupx", "--noconfirm", "--name", NAME, "--specpath", tmp,
                "--workpath", tmp, "--distpath", str(ROOT / "dist"),
                "--paths", str(ROOT)]
        for module in optional_modules(ROOT):
            args.extend(["--hidden-import", module])
        args.append(str(ROOT / "packaging" / "preview" / "entry.py"))
        subprocess.run(args, cwd=ROOT, env=env, check=True)
    exe = ROOT / "dist" / NAME / (NAME + ".exe")
    subprocess.run([exe, "--self-test"], cwd=scratch, stdin=subprocess.DEVNULL, check=True)


if __name__ == "__main__":
    build()
