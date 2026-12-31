import importlib.util
import io
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from zipfile import ZipFile

import pefile
from PyInstaller.archive.readers import CArchiveReader

ROOT = Path(__file__).resolve().parents[2]


def load_script(name):
    path = ROOT / "packaging" / "preview" / (name + ".py")
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


entry = load_script("entry")
build = load_script("build")
PACKAGE = ROOT / "dist" / build.NAME
EXE = PACKAGE / (build.NAME + ".exe")


class Console(unittest.TestCase):
    def test_local(self):
        self.assertIn("未见8张", entry.check_local())

    def test_failure(self):
        with patch.object(entry, "check_local", side_effect=RuntimeError("private")), \
                patch("sys.stderr", new_callable=io.StringIO) as err, \
                patch("sys.stdout", new_callable=io.StringIO):
            self.assertEqual(entry.main(["--self-test"]), 1)
            self.assertNotIn("private", err.getvalue())

    def test_discovery(self):
        with TemporaryDirectory(dir=ROOT / "scratch") as tmp:
            root = Path(tmp)
            manual = root / "src/manual"
            manual.mkdir(parents=True)
            self.assertEqual(list(build.optional_modules(root)), [])
            (manual / "__init__.py").touch()
            (root / "src/settings.py").touch()
            self.assertEqual(list(build.optional_modules(root)), ["src.manual", "src.settings"])

    def test_forward(self):
        with patch.object(entry, "find_spec", return_value=True), \
                patch.object(entry, "import_module") as load:
            load.return_value.main.return_value = 7
            for argv in ([], ["--demo"], ["--self-test", "手牌 手牌"]):
                self.assertEqual(entry.main(argv), 7)
                load.assert_called_with("src.manual")
                load.return_value.main.assert_called_with(argv)


class Frozen(unittest.TestCase):
    def invoke(self, exe, cwd, *args):
        env = {k: os.environ[k] for k in ("SystemRoot", "TEMP", "TMP")}
        env["PATH"] = str(Path(env["SystemRoot"]) / "System32")
        return subprocess.run([exe, *args], cwd=cwd, env=env, encoding="utf-8",
                              capture_output=True, stdin=subprocess.DEVNULL, timeout=20)

    def test_relocation(self):
        with TemporaryDirectory(dir=ROOT / "scratch") as tmp:
            copy = Path(tmp) / "离线 预打包"
            shutil.copytree(PACKAGE, copy)
            cwd = Path(tmp) / "空白 目录"
            cwd.mkdir()
            for exe, work in ((EXE, cwd), (copy / EXE.name, Path(tmp)),
                              (copy / EXE.name, cwd)):
                run = self.invoke(exe, work, "--self-test")
                self.assertEqual(run.returncode, 0, run.stderr)
                self.assertIn("离线自检通过", run.stdout)
                for name in ("src.manual", "src.settings"):
                    status = "已包含" if name in build.optional_modules(ROOT) else "未包含"
                    self.assertIn(name + " " + status, run.stdout)
            if "src.manual" in build.optional_modules(ROOT):
                for args, expected in ((["--demo"], "建议打 1z"),
                                       (["--help"], EXE.name),
                                       (["--hand", "12340m123p123s77z", "--draw", "1z",
                                         "--format", "hanchan"], "半庄战")):
                    run = self.invoke(copy / EXE.name, cwd, *args)
                    self.assertEqual(run.returncode, 0, run.stderr)
                    self.assertIn(expected, run.stdout)
                bad = self.invoke(copy / EXE.name, cwd, "--hand", "1z", "--draw", "2z")
                self.assertEqual(bad.returncode, 2)
                self.assertIn("输入错误", bad.stderr)
            else:
                for args in ([], ["--demo"]):
                    run = self.invoke(EXE, cwd, *args)
                    self.assertEqual(run.returncode, 2)
                    self.assertIn("预打包", run.stderr)
            self.assertEqual(list(cwd.iterdir()), [])

    def test_turn_import_without_worker(self):
        with TemporaryDirectory(dir=ROOT / "scratch") as tmp:
            copy = Path(tmp) / "逐巡 体验"
            shutil.copytree(PACKAGE, copy)
            exe = copy / EXE.name
            template = self.invoke(exe, tmp, "--turn-template", "hanchan")
            self.assertEqual(template.returncode, 0, template.stderr)
            path = Path(tmp) / "合成 逐巡.json"
            path.write_text(template.stdout, encoding="utf-8")
            run = self.invoke(exe, tmp, "--turn-file", str(path))
            self.assertEqual(run.returncode, 0, run.stderr)
            self.assertIn("本人视角导入 半庄战", run.stdout)
            self.assertIn("Akagi 未启用", run.stdout)
            self.assertIn("【本地牌效】", run.stdout)

    def test_native(self):
        files = [p for p in PACKAGE.rglob("*") if p.is_file()]
        self.assertIn(EXE, files)
        imports = set()
        for path in files:
            if path == PACKAGE / "_internal/base_library.zip":
                with ZipFile(path) as archive:
                    for name in archive.namelist():
                        self.assertTrue(name.endswith(".pyc"), name)
                        self.assertIn(name.split("/")[0].removesuffix(".pyc"),
                                      sys.stdlib_module_names)
                continue
            if path != EXE:
                self.assertEqual(path.parent, PACKAGE / "_internal")
                self.assertIn(path.suffix.lower(), {".pyd", ".dll"})
            with pefile.PE(str(path), fast_load=True) as pe:
                self.assertEqual(pe.FILE_HEADER.Machine, 0x8664, path.name)
                if path == EXE:
                    self.assertEqual(pe.OPTIONAL_HEADER.Subsystem, 3)
                pe.parse_data_directories(directories=[pefile.DIRECTORY_ENTRY["IMAGE_DIRECTORY_ENTRY_IMPORT"]])
                imports.update(i.dll.decode().lower() for i in getattr(pe, "DIRECTORY_ENTRY_IMPORT", []))
        external = imports - {p.name.lower() for p in files}
        system = set(("advapi32 api-ms-win-core-path-l1-1-0 bcrypt crypt32 iphlpapi "
                      "kernel32 ole32 oleaut32 rpcrt4 user32 version ws2_32").split())
        self.assertFalse(external - {n + ".dll" for n in system}, external)

    def test_embedded(self):
        bundle = CArchiveReader(str(EXE))
        self.assertEqual(set(bundle.toc), set(
            "struct pyimod01_archive pyimod02_importers pyimod03_ctypes pyimod04_pywin32 "
            "pyiboot01_bootstrap pyi_rth_inspect pyi_rth_pkgutil pyi_rth_multiprocessing "
            "entry PYZ.pyz".split()))
        pyz = bundle.open_embedded_archive("PYZ.pyz")
        allowed = {"src." + n for n in ("akagi", "codex_client", "decision",
                                        "domain", "mahjong", "replay")}
        allowed.update(build.optional_modules(ROOT))
        for name in pyz.toc:
            # Endgame projections use the match calendar and settlement rules.
            if name in {"src", "src.rules", "src.rules.match"}:
                continue
            if name.startswith("src."):
                self.assertIn(".".join(name.split(".")[:2]), allowed)
            else:
                self.assertIn(name.split(".")[0], sys.stdlib_module_names)
        for module in build.optional_modules(ROOT):
            self.assertIn(module, pyz.toc)

    def test_build_paths(self):
        roots = (ROOT, Path(sys.prefix), Path(sys.base_prefix), Path.home())
        markers = {s.lower().encode(enc) for root in roots
                   for s in (str(root), root.as_posix()) for enc in ("utf-8", "utf-16le")}

        def scan(name, data):
            raw = data.lower()
            self.assertFalse(any(marker in raw for marker in markers), name)

        for path in PACKAGE.rglob("*"):
            if path.is_file():
                scan(path.name, path.read_bytes())
        with ZipFile(PACKAGE / "_internal/base_library.zip") as archive:
            for name in archive.namelist():
                scan(name, archive.read(name))
        bundle = CArchiveReader(str(EXE))
        for name in bundle.toc:
            scan(name, bundle.extract(name))
        pyz = bundle.open_embedded_archive("PYZ.pyz")
        for name in pyz.toc:
            scan(name, pyz.extract(name, raw=True) or b"")
