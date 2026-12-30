import contextlib
import io
import re
import subprocess
from pathlib import Path
import tempfile
import tomllib
import unittest

from unittest.mock import patch

from scripts import run_tests


def normalize(pin):
    name, version = pin.split("==")
    return re.sub(r"[-_.]+", "-", name.lower()), version


class EnvironmentTests(unittest.TestCase):
    def test_declared_pins_in_lock(self):
        root = run_tests.ROOT
        config = tomllib.loads((root / "pyproject.toml").read_text(encoding="utf8"))
        pins = set()
        for line in (root / "scripts/windows-py313.lock").read_text().splitlines():
            if line and not line.startswith("#"):
                self.assertRegex(line, r"^\S+==\S+ --hash=sha256:[a-f0-9]{64}$")
                pins.add(normalize(line.split()[0]))
        required = config["build-system"]["requires"] + config["project"]["dependencies"]
        for group in config["project"]["optional-dependencies"].values():
            required.extend(group)
        for pin in required:
            self.assertIn(normalize(pin), pins)

    def test_same_module_names_and_failure_propagation(self):
        scratch = run_tests.ROOT / "scratch"
        scratch.mkdir(exist_ok=True)
        with (
            tempfile.TemporaryDirectory(dir=scratch) as tmp,
            contextlib.redirect_stdout(io.StringIO()) as log,
        ):
            root = Path(tmp)
            for name, passes in [("TASK-001", False), ("TASK-002", True)]:
                directory = root / "tests" / name
                directory.mkdir(parents=True)
                (directory / "test_same.py").write_text(
                    "import unittest\nclass Case(unittest.TestCase):\n"
                    f"    def test_result(self): self.assertTrue({passes})\n"
                )
            # Suppress the intentional child failure in the outer test log.
            run = subprocess.run
            with patch.object(run_tests.subprocess, "run",
                              side_effect=lambda *a, **kw: run(*a, **kw, capture_output=True)):
                self.assertFalse(run_tests.run_python(root))
            self.assertIn("Python suites: 2, failed: ['TASK-001']", log.getvalue())
            self.assertTrue(run_tests.run_rust(root))
            self.assertIn("SKIP TASK-004", log.getvalue())
