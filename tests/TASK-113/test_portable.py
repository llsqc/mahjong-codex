"""Synthetic inventory only. No file discovery or product imports."""
from dataclasses import dataclass, replace
import unittest


APP = "app/MahjongCodex."
MODULES = "App Domain Desktop Vision WebFlow Akagi Codex Decision Replay"
REQUIRED = {
    APP + "App.exe",
    APP + "App.deps.json",
    APP + "App.runtimeconfig.json",
    *(APP + name + ".dll" for name in MODULES.split()),
    "README.txt",
    "licenses/THIRD-PARTY-NOTICES.txt",
}
# Representatives only, never an exhaustive runtime inventory.
RUNTIME = {"app/coreclr.dll", "app/hostfxr.dll", "app/PresentationFramework.dll"}
ALLOWED = REQUIRED | RUNTIME


@dataclass(frozen=True)
class Entry:
    path: str
    kind: str = "regular"
    findings: tuple[str, ...] = ()
    approved: bool = True
    digest_matches: bool = True


def inspect(entries):
    seen = set()
    failures = set()
    for item in entries:
        if item.path not in ALLOWED:
            failures.add("unexpected")
        if item.path in seen:
            failures.add("duplicate")
        seen.add(item.path)
        if item.kind != "regular":
            failures.add("unsafe_type")
        if item.findings:
            failures.add("content")
        if item.approved is not True:
            failures.add("approval")
        if item.digest_matches is not True:
            failures.add("integrity")
    if REQUIRED - seen:
        failures.add("missing_file")
    if RUNTIME - seen:
        failures.add("missing_runtime")
    return failures


class InventoryTests(unittest.TestCase):
    def setUp(self):
        self.clean = [Entry(path) for path in sorted(ALLOWED)]

    def test_complete(self):
        self.assertEqual(inspect(reversed(self.clean)), set())

    def test_each_dependency_required(self):
        for item in self.clean:
            with self.subTest(item=item):
                expected = "missing_runtime" if item.path in RUNTIME else "missing_file"
                self.assertEqual(inspect(x for x in self.clean if x != item), {expected})

    def test_private_and_unapproved_payloads(self):
        for path in (
            "auth.json", ".codex/config.toml", "settings.json", "inspector.jsonl",
            "logs/game.log", "capture.png", "fixtures/state.json", ".git/config",
            "app/model.onnx", "app/weights.bin", "app/akagi-probe.exe",
            "app/python313.dll", "app/plugin.pyd", "app/extra.dll", "fonts/ui.ttf",
            "app/archive.zip", "app/MahjongCodex.App.pdb",
        ):
            with self.subTest(path=path):
                self.assertEqual(inspect(self.clean + [Entry(path)]), {"unexpected"})

    def test_canonical_spelling_and_duplicates(self):
        for path in ("../README.txt", "C:/README.txt", "//host/share/README.txt",
                     "app/../README.txt", r"app\coreclr.dll", "README.txt:stream",
                     "README.txt.", "README.txt ", "readme.txt", "README.txt\0"):
            with self.subTest(path=path):
                self.assertEqual(inspect(self.clean + [Entry(path)]), {"unexpected"})
        self.assertEqual(inspect(self.clean * 2), {"duplicate"})

    def test_allowed_name_cannot_override_evidence(self):
        for changes, reason in (
            (dict(kind="reparse"), "unsafe_type"),
            (dict(kind="hardlink"), "unsafe_type"),
            (dict(findings=("token", "dev_path")), "content"),
            (dict(findings=("embedded_weights",)), "content"),
            (dict(approved=False), "approval"),
            (dict(approved=None), "approval"),
            (dict(digest_matches=False), "integrity"),
        ):
            with self.subTest(changes=changes):
                altered = replace(self.clean[0], **changes)
                self.assertEqual(inspect([altered, *self.clean[1:]]), {reason})


class UpgradeTests(unittest.TestCase):
    def setUp(self):
        self.old = ("A", "profile-1")
        self.new = ("B", "profile-2")
        self.active = self.old
        self.profiles = {"profile-1": {"schema": 1, "style": "balanced"}}

    def stage(self, healthy=True):
        source = self.profiles[self.active[1]]
        if source.get("schema") != 1 or source.get("style") != "balanced":
            return "unsupported"
        if self.new[1] in self.profiles:
            return "occupied"
        self.profiles[self.new[1]] = {"schema": 2, "play_style": source["style"]}
        if not healthy:
            return "failed"
        self.active = self.new
        return "switched"

    def rollback(self):
        if self.active == self.new and self.old[1] in self.profiles:
            self.active = self.old

    def test_switch_and_repeat_rollback_preserve_both_profiles(self):
        self.assertEqual(self.stage(), "switched")
        self.assertEqual(self.active, self.new)
        self.assertEqual(self.profiles["profile-2"]["play_style"], "balanced")
        self.profiles["profile-2"]["extra"] = 42
        self.rollback()
        self.rollback()
        self.assertEqual(self.active, self.old)
        self.assertEqual(self.profiles["profile-1"], {"schema": 1, "style": "balanced"})
        self.assertEqual(self.profiles["profile-2"]["extra"], 42)

    def test_failed_probe_then_retry_cannot_overwrite(self):
        self.assertEqual(self.stage(healthy=False), "failed")
        self.profiles["profile-2"]["extra"] = 42
        self.assertEqual(self.stage(), "occupied")
        self.assertEqual(self.profiles["profile-2"]["extra"], 42)
        self.assertEqual(self.active, self.old)

    def test_future_schema_stops_before_write(self):
        self.profiles["profile-1"]["schema"] = 99
        self.assertEqual(self.stage(), "unsupported")
        self.assertEqual(self.active, self.old)
        self.assertNotIn("profile-2", self.profiles)
